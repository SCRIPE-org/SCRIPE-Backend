using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.RowLevelSecurity;
using Core.Domain.Events;
using Core.Domain.ReferenceData;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionChangedEvent emitted by the Entitlements module.
/// Updates the tenant's permissions in the Identity module based on the new subscription.
/// Also auto-syncs the tenant's super admin role to have all available permissions.
/// </summary>
public sealed partial class SubscriptionChangedEventHandler
    : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ITenantPermissionManager _tenantPermissionManager;
    private readonly ITenantPermissionRepository _tenantPermissionRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILogger<SubscriptionChangedEventHandler> _logger;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly Core.Application.Abstractions.IPermissionCatalogCache? _permissionCatalog;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IStaticNavigationCatalogInvalidator? _staticCatalogInvalidator;
    private readonly IRlsElevationScope? _rlsElevation;

    public SubscriptionChangedEventHandler(
        ITenantPermissionManager tenantPermissionManager,
        ITenantPermissionRepository tenantPermissionRepo,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache,
        ILogger<SubscriptionChangedEventHandler> logger,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null,
        Core.Application.Abstractions.IPermissionCatalogCache? permissionCatalog = null,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null,
        IStaticNavigationCatalogInvalidator? staticCatalogInvalidator = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantPermissionManager = tenantPermissionManager;
        _tenantPermissionRepo = tenantPermissionRepo;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
        _logger = logger;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
        _permissionCatalog = permissionCatalog;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
        _staticCatalogInvalidator = staticCatalogInvalidator;
        _rlsElevation = rlsElevation;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var @event = notification.Event;

        _logger.LogInformation(
            "Handling SubscriptionChangedEvent for Tenant {TenantId}. EditionId: {EditionId}, Status: {Status}",
            @event.TenantId,
            @event.EditionId,
            @event.SubscriptionStatus
        );

        try
        {
            using var rlsScope = BeginSubscriptionSyncScope();
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            var isInternalTenant = tenant?.IsInternal == true;
            if (isInternalTenant)
            {
                if (
                    @event.IsRevocation
                    || @event.SubscriptionStatus
                        is "Suspended"
                            or "Canceled"
                            or "Expired"
                            or "PendingPayment"
                    || !string.Equals(
                        @event.EditionName,
                        InternalTenantConstants.ScripeInternalEditionName,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    _logger.LogWarning(
                        "Ignoring destructive or commercial SubscriptionChangedEvent for internal tenant {TenantId} (Edition: {EditionName}, Status: {Status}, IsRevocation: {IsRevocation}).",
                        @event.TenantId,
                        @event.EditionName,
                        @event.SubscriptionStatus,
                        @event.IsRevocation
                    );
                    return;
                }
                if (tenant != null)
                {
                    tenant.EditionName = InternalTenantConstants.ScripeInternalEditionName;
                    tenant.EditionEndDate = null;
                    tenant.IsSuspended = false;
                    _tenantRepository.Update(tenant);
                }
            }
            else if (tenant != null)
            {
                tenant.EditionName = @event.EditionName;
                tenant.EditionEndDate = @event.EndDate;
                tenant.IsSuspended = @event.SubscriptionStatus is "Suspended";
                _tenantRepository.Update(tenant);
            }

            // ── GAP-G Fix: Status-aware permission sync ──
            // If the subscription is revoked (Canceled/Expired/PendingPayment),
            // REMOVE all permissions instead of granting them.
            if (@event.IsRevocation)
            {
                _logger.LogWarning(
                    "Subscription revoked for Tenant {TenantId} (Status: {Status}) — revoking ALL permissions",
                    @event.TenantId,
                    @event.SubscriptionStatus
                );

                // Sync with empty modules/features = remove everything
                var revokeResult = await _tenantPermissionManager.SyncPermissionsForModulesAsync(
                    @event.TenantId,
                    Enumerable.Empty<string>(),
                    new Dictionary<string, string>(),
                    @event.AssignedByAdminId,
                    cancellationToken
                );

                _logger.LogInformation(
                    "Revoked permissions for Tenant {TenantId}: Removed {Removed}",
                    @event.TenantId,
                    revokeResult.Removed
                );

                // Also clear super admin role permissions
                await SyncSuperAdminRolePermissionsAsync(@event.TenantId, cancellationToken);

                // H-11: Invalidate admin permission cache, role/tenant caches, and navigation stamps.
                _permissionCache.InvalidateAll();
                await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
                    @event.TenantId,
                    descendantIds: null,
                    _cacheService,
                    _navCacheStampService,
                    _staticCatalogInvalidator,
                    cancellationToken
                );
                if (_verifiedOriginEvaluator is not null)
                {
                    await _verifiedOriginEvaluator.EvictTenantDomainsAsync(
                        @event.TenantId,
                        cancellationToken
                    );
                }
                return;
            }

            // ── GRANT PATH: Active / Trialing subscriptions ──
            // Apply canonical pack defaults using TryAdd ONLY so explicit TenantFeatureOverrides
            // ("false") and explicit EditionFeatures are never overwritten.
            var effectiveFeatures = new Dictionary<string, string>(
                @event.EffectiveFeatures,
                StringComparer.OrdinalIgnoreCase
            );
            Core.Application.Common.FeaturePackExpansion.ApplyVenuePackDefaults(effectiveFeatures);

            var enabledModuleSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in effectiveFeatures)
            {
                if (
                    string.Equals(kvp.Value, "true", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(kvp.Key)
                )
                {
                    var prefix = kvp.Key.Split('.')[0];
                    if (!string.IsNullOrWhiteSpace(prefix))
                        enabledModuleSet.Add(prefix);
                }
            }

            if (_permissionCatalog is not null)
            {
                foreach (var perm in _permissionCatalog.GetAll())
                {
                    if (perm.PlatformOnly || string.IsNullOrWhiteSpace(perm.RequiredModule))
                        continue;

                    if (
                        perm.IsGloballyAvailable
                        || _permissionCatalog.IsFeatureSatisfied(perm.Code, effectiveFeatures)
                    )
                    {
                        enabledModuleSet.Add(perm.RequiredModule);
                    }
                }
            }

            var enabledModules = enabledModuleSet.ToList();

            var result = await _tenantPermissionManager.SyncPermissionsForModulesAsync(
                @event.TenantId,
                enabledModules,
                effectiveFeatures,
                @event.AssignedByAdminId,
                cancellationToken
            );

            _logger.LogInformation(
                "Successfully updated permissions for Tenant {TenantId} (Status: {Status}). Added: {Added}, Removed: {Removed}",
                @event.TenantId,
                @event.SubscriptionStatus,
                result.Added,
                result.Removed
            );

            // ── Bundle Expansion Processing ──
            if (@event.BundleExpansions?.Count > 0)
            {
                var allGrantCodes = @event
                    .BundleExpansions.SelectMany(b => b.GrantPermissionCodes)
                    .ToHashSet();
                var allDenyCodes = @event
                    .BundleExpansions.SelectMany(b => b.DenyPermissionCodes)
                    .ToHashSet();

                // Deny trumps grant across all bundles
                allGrantCodes.ExceptWith(allDenyCodes);

                var bundleResult = await _tenantPermissionManager.SyncBundlePermissionsAsync(
                    @event.TenantId,
                    allGrantCodes,
                    allDenyCodes,
                    @event.AssignedByAdminId,
                    cancellationToken
                );

                _logger.LogInformation(
                    "Bundle expansion for Tenant {TenantId}: +{Added} -{Removed} from {BundleCount} bundles",
                    @event.TenantId,
                    bundleResult.Added,
                    bundleResult.Removed,
                    @event.BundleExpansions.Count
                );
            }

            // Auto-sync super admin role permissions
            await SyncSuperAdminRolePermissionsAsync(@event.TenantId, cancellationToken);

            // H-11: Invalidate admin permission cache, role/tenant caches, and navigation stamps.
            _permissionCache.InvalidateAll();
            await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
                @event.TenantId,
                descendantIds: null,
                _cacheService,
                _navCacheStampService,
                _staticCatalogInvalidator,
                cancellationToken
            );
            if (_verifiedOriginEvaluator is not null)
            {
                await _verifiedOriginEvaluator.EvictTenantDomainsAsync(
                    @event.TenantId,
                    cancellationToken
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating permissions for Tenant {TenantId} during SubscriptionChangedEvent processing.",
                @event.TenantId
            );

            throw;
        }
    }
}
