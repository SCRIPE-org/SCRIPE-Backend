using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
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
public sealed class SubscriptionChangedEventHandler : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ITenantPermissionManager _tenantPermissionManager;
    private readonly ITenantPermissionRepository _tenantPermissionRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILogger<SubscriptionChangedEventHandler> _logger;

    public SubscriptionChangedEventHandler(
        ITenantPermissionManager tenantPermissionManager,
        ITenantPermissionRepository tenantPermissionRepo,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork,
        IAdminPermissionCache permissionCache,
        ILogger<SubscriptionChangedEventHandler> logger
    )
    {
        _tenantPermissionManager = tenantPermissionManager;
        _tenantPermissionRepo = tenantPermissionRepo;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _unitOfWork = unitOfWork;
        _permissionCache = permissionCache;
        _logger = logger;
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
            // Update cached Edition info and suspension state on the Tenant entity
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            var isInternalTenant =
                tenant?.IsInternal == true
                || @event.TenantId == InternalTenantConstants.ScripeTenantId;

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
                // Sync IsSuspended so the Identity tenant list reflects true suspension state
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

                // H-11: Invalidate admin permission cache so admins reload on next request
                _permissionCache.InvalidateAll();
                return;
            }

            // ── GRANT PATH: Active / Trialing subscriptions ──
            var enabledModules = @event
                .EffectiveFeatures.Where(kvp => kvp.Value?.ToLower() == "true")
                .Select(kvp => kvp.Key.Split('.')[0])
                .Distinct()
                .ToList();

            // Product pack expansion: The unified Venue capability pack includes CatalogPricing and Finance
            var effectiveFeatures = new Dictionary<string, string>(
                @event.EffectiveFeatures,
                StringComparer.OrdinalIgnoreCase
            );
            if (enabledModules.Contains("Venue"))
            {
                if (!enabledModules.Contains("CatalogPricing"))
                    enabledModules.Add("CatalogPricing");
                if (!enabledModules.Contains("Finance"))
                    enabledModules.Add("Finance");

                effectiveFeatures["CatalogPricing.Enabled"] = "true";
                effectiveFeatures["CatalogPricing.DynamicRules.Enabled"] = "true";
                effectiveFeatures["CatalogPricing.TaxesDiscounts.Enabled"] = "true";
                effectiveFeatures["Finance.Enabled"] = "true";
            }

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

            // H-11: Invalidate admin permission cache so admins reload updated permissions
            _permissionCache.InvalidateAll();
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

    /// <summary>
    /// Auto-syncs the tenant's super admin role to have ALL tenant permissions.
    /// Pattern: find role → unlock → nuke old perms → add all new → lock.
    /// </summary>
    private async Task SyncSuperAdminRolePermissionsAsync(Guid tenantId, CancellationToken ct)
    {
        var superAdminRole = await _roleRepository.GetTenantSuperAdminRoleAsync(tenantId, ct);
        if (superAdminRole == null)
        {
            _logger.LogWarning(
                "No super admin role found for Tenant {TenantId} — skipping role permission sync",
                tenantId
            );
            return;
        }

        // Get all tenant permission IDs (the full pool)
        var tenantPermissionIds = await _tenantPermissionRepo.GetPermissionIdsForTenantAsync(
            tenantId,
            ct
        );
        var permIdList = tenantPermissionIds.ToList();

        // Unlock → Nuke → Add → Lock
        // 1. Unlock the role so Guardian triggers don't block permission changes
        // Must use filter-bypassing method since this runs from system admin context
        var trackedRole = await _roleRepository.GetByIdIgnoringFiltersAsync(superAdminRole.Id, ct);
        if (trackedRole == null)
            return;

        trackedRole.IsPermissionLocked = false;
        await _unitOfWork.SaveChangesAsync(ct);

        // 2. Remove all existing role permissions
        await _roleRepository.RemoveAllPermissionsDirectAsync(superAdminRole.Id, ct);

        // 3. Add all tenant permissions to the super admin role
        if (permIdList.Count > 0)
        {
            var newRolePermissions = permIdList.Select(permId => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superAdminRole.Id,
                PermissionId = permId,
                ScopeOverride = "hierarchy", // Super admin sees all children
                RestrictedFieldsJson = "[]",
            });

            await _roleRepository.AddPermissionsDirectAsync(newRolePermissions, ct);
        }

        // 4. Re-lock the role
        trackedRole.IsPermissionLocked = true;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Synced super admin role for Tenant {TenantId}: {Count} permissions assigned",
            tenantId,
            permIdList.Count
        );
    }
}
