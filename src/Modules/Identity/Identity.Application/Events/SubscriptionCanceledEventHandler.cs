using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles SubscriptionCanceledEvent emitted by the Entitlements module.
/// Deactivates ALL tenant admins and sets Tenant.IsSuspended when the subscription is canceled.
/// Canceled tenants cannot resume — they must create a new subscription.
/// </summary>
public sealed class SubscriptionCanceledEventHandler
    : IDomainEventHandler<SubscriptionCanceledEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionCanceledEventHandler> _logger;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly Core.Application.Abstractions.IAdminPermissionCache? _permissionCache;
    private readonly Core.Application.Caching.ITenantFeatureCacheInvalidator? _featureCacheInvalidator;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IStaticNavigationCatalogInvalidator? _staticCatalogInvalidator;

    public SubscriptionCanceledEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionCanceledEventHandler> logger,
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
        DomainEventNotification<SubscriptionCanceledEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, ct);
        if (tenant?.IsInternal == true)
        {
            _logger.LogWarning(
                "Ignoring SubscriptionCanceledEvent for internal tenant {TenantId}.",
                @event.TenantId
            );
            return;
        }

        _logger.LogWarning(
            "SubscriptionCanceledEvent received for Tenant {TenantId}. Deactivating all admins permanently. Reason: {Reason}",
            @event.TenantId,
            @event.Reason
        );

        // 1. Deactivate all admins (active or not) for this tenant
        var (admins, _) = await _adminRepository.GetPagedAsync(
            page: 1,
            pageSize: 10000,
            accessibleTenantIds: new[] { @event.TenantId },
            ct: ct
        );

        if (admins.Count > 0)
        {
            var adminIds = admins.Select(a => a.Id).ToList();
            var affected = await _adminRepository.BulkUpdateStatusAsync(
                ids: adminIds,
                isActive: false,
                ct: ct
            );

            _logger.LogWarning(
                "Deactivated {Count} admins for Tenant {TenantId} due to subscription cancellation.",
                affected,
                @event.TenantId
            );
        }

        // 2. Set Tenant.IsSuspended = true with reason (type = Canceled)
        if (tenant != null)
        {
            // H3: Clear stale edition info on cancellation
            tenant.EditionName = null;

            if (!tenant.IsSuspended)
            {
                tenant.Suspend(@event.Reason ?? "Subscription canceled.", "Canceled");
            }
            _tenantRepository.Update(tenant);
        }

        // 3. Cascade SUSPENSION (not cancellation) to ALL descendant tenants
        //    Children are suspended, not canceled — admin can later re-assign them
        var descendantIds = await _tenantRepository.GetDescendantIdsAsync(@event.TenantId, ct);
        if (descendantIds.Count > 0)
        {
            foreach (var childId in descendantIds)
            {
                var child = await _tenantRepository.GetByIdAsync(childId, ct);
                if (child != null && !child.IsSuspended)
                {
                    child.Suspend("Parent tenant canceled.", "ParentCanceled");
                    _tenantRepository.Update(child);
                }
            }

            // Deactivate all admins across all descendant tenants
            var (childAdmins, _) = await _adminRepository.GetPagedAsync(
                page: 1,
                pageSize: int.MaxValue, // H2: no artificial ceiling
                accessibleTenantIds: descendantIds.ToArray(),
                ct: ct
            );

            if (childAdmins.Count > 0)
            {
                var childAdminIds = childAdmins.Select(a => a.Id).ToList();
                var childAffected = await _adminRepository.BulkUpdateStatusAsync(
                    ids: childAdminIds,
                    isActive: false,
                    ct: ct
                );

                _logger.LogWarning(
                    "Cascade: Deactivated {Count} admins across {DescendantCount} descendant tenants of Tenant {TenantId} due to parent cancellation.",
                    childAffected,
                    descendantIds.Count,
                    @event.TenantId
                );
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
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
            ct
        );
        if (_verifiedOriginEvaluator is not null)
            await _verifiedOriginEvaluator.EvictTenantHierarchyAsync(
                @event.TenantId,
                descendantIds,
                ct
            );
    }
}
