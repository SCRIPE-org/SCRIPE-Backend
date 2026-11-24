using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionExpiredEvent emitted by the Entitlements module.
/// Deactivates ALL tenant admins AND suspends the tenant, consistent with suspend/cancel handlers.
/// </summary>
public sealed class SubscriptionExpiredEventHandler : IDomainEventHandler<SubscriptionExpiredEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionExpiredEventHandler> _logger;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly Core.Application.Abstractions.IAdminPermissionCache? _permissionCache;
    private readonly Core.Application.Caching.ITenantFeatureCacheInvalidator? _featureCacheInvalidator;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IStaticNavigationCatalogInvalidator? _staticCatalogInvalidator;

    public SubscriptionExpiredEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ILogger<SubscriptionExpiredEventHandler> logger,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null,
        Core.Application.Abstractions.IAdminPermissionCache? permissionCache = null,
        Core.Application.Caching.ITenantFeatureCacheInvalidator? featureCacheInvalidator = null,
        ICacheService? cacheService = null,
        INavigationCacheStampService? navCacheStampService = null,
        IStaticNavigationCatalogInvalidator? staticCatalogInvalidator = null
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
        _permissionCache = permissionCache;
        _featureCacheInvalidator = featureCacheInvalidator;
        _cacheService = cacheService;
        _navCacheStampService = navCacheStampService;
        _staticCatalogInvalidator = staticCatalogInvalidator;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionExpiredEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var @event = notification.Event;

        _logger.LogWarning(
            "SubscriptionExpiredEvent received for Tenant {TenantId}. Deactivating all admins and suspending tenant.",
            @event.TenantId
        );

        try
        {
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            if (tenant?.IsInternal == true)
            {
                _logger.LogWarning(
                    "Ignoring SubscriptionExpiredEvent for internal tenant {TenantId}.",
                    @event.TenantId
                );
                return;
            }

            // 1. Deactivate all active admins for this tenant
            var (admins, _) = await _adminRepository.GetPagedAsync(
                page: 1,
                pageSize: int.MaxValue, // H2: no artificial ceiling
                isActive: true,
                accessibleTenantIds: new[] { @event.TenantId },
                ct: cancellationToken
            );

            if (admins.Count > 0)
            {
                var adminIds = admins.Select(a => a.Id).ToList();
                var affected = await _adminRepository.BulkUpdateStatusAsync(
                    ids: adminIds,
                    isActive: false,
                    deactivationReason: "SubscriptionExpired", // H1: track reason
                    ct: cancellationToken
                );

                _logger.LogWarning(
                    "Deactivated {Count} admins for Tenant {TenantId} due to subscription expiration.",
                    affected,
                    @event.TenantId
                );
            }

            // 2. Suspend the tenant and clear stale edition info (H3)
            if (tenant != null)
            {
                tenant.EditionName = null; // H3: clear stale edition info
                if (!tenant.IsSuspended)
                {
                    tenant.Suspend(@event.Reason ?? "Subscription expired.");
                }
                _tenantRepository.Update(tenant);
            }

            // H4: Cascade suspension to ALL descendant tenants (matching Cancel handler)
            var descendantIds = await _tenantRepository.GetDescendantIdsAsync(
                @event.TenantId,
                cancellationToken
            );
            if (descendantIds.Count > 0)
            {
                foreach (var childId in descendantIds)
                {
                    var child = await _tenantRepository.GetByIdAsync(childId, cancellationToken);
                    if (child != null && !child.IsSuspended)
                    {
                        child.Suspend("Parent tenant subscription expired.", "ParentExpired");
                        _tenantRepository.Update(child);
                    }
                }

                // Deactivate all admins across all descendant tenants
                var (childAdmins, _) = await _adminRepository.GetPagedAsync(
                    page: 1,
                    pageSize: int.MaxValue, // H2: no artificial ceiling
                    accessibleTenantIds: descendantIds.ToArray(),
                    ct: cancellationToken
                );

                if (childAdmins.Count > 0)
                {
                    var childAdminIds = childAdmins.Select(a => a.Id).ToList();
                    var childAffected = await _adminRepository.BulkUpdateStatusAsync(
                        ids: childAdminIds,
                        isActive: false,
                        deactivationReason: "SubscriptionExpired", // H1: track reason
                        ct: cancellationToken
                    );

                    _logger.LogWarning(
                        "Cascade: Deactivated {Count} admins across {DescendantCount} descendant tenants of Tenant {TenantId} due to parent expiration.",
                        childAffected,
                        descendantIds.Count,
                        @event.TenantId
                    );
                }
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _featureCacheInvalidator?.InvalidateTenant(@event.TenantId);
            foreach (var childId in descendantIds)
                _featureCacheInvalidator?.InvalidateTenant(childId);
            _permissionCache?.InvalidateAll();
            await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
                @event.TenantId,
                descendantIds,
                _cacheService,
                _navCacheStampService,
                _staticCatalogInvalidator,
                cancellationToken
            );
            if (_verifiedOriginEvaluator is not null)
            {
                await _verifiedOriginEvaluator.EvictTenantHierarchyAsync(
                    @event.TenantId,
                    descendantIds,
                    cancellationToken
                );
            }

            _logger.LogInformation(
                "Successfully suspended Tenant {TenantId} due to subscription expiration.",
                @event.TenantId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error suspending Tenant {TenantId} during SubscriptionExpiredEvent processing.",
                @event.TenantId
            );
            throw;
        }
    }
}
