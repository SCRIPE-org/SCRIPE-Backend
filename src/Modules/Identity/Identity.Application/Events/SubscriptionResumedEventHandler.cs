using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles SubscriptionResumedEvent emitted by the Entitlements module.
/// Reactivates ALL tenant admins and clears the Tenant.IsSuspended flag,
/// allowing admins to log back in.
/// </summary>
public sealed class SubscriptionResumedEventHandler : IDomainEventHandler<SubscriptionResumedEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionResumedEventHandler> _logger;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly Core.Application.Abstractions.IAdminPermissionCache? _permissionCache;
    private readonly Core.Application.Caching.ITenantFeatureCacheInvalidator? _featureCacheInvalidator;
    private readonly ICacheService? _cacheService;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IStaticNavigationCatalogInvalidator? _staticCatalogInvalidator;

    public SubscriptionResumedEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionResumedEventHandler> logger,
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
        DomainEventNotification<SubscriptionResumedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        _logger.LogInformation(
            "SubscriptionResumedEvent received for Tenant {TenantId}. Reactivating all admins and clearing suspension.",
            @event.TenantId
        );

        // 1. Reactivate all inactive admins for this tenant
        var (admins, _) = await _adminRepository.GetPagedAsync(
            page: 1,
            pageSize: int.MaxValue, // H2: no artificial ceiling
            isActive: false,
            accessibleTenantIds: new[] { @event.TenantId },
            ct: ct
        );

        if (admins.Count > 0)
        {
            var adminIds = admins.Select(a => a.Id).ToList();
            var affected = await _adminRepository.BulkUpdateStatusAsync(
                ids: adminIds,
                isActive: true,
                deactivationReasonFilter: "SubscriptionSuspended", // H1: only reactivate subscription-deactivated admins
                ct: ct
            );

            _logger.LogInformation(
                "Reactivated {Count} admins for Tenant {TenantId} due to subscription resume.",
                affected,
                @event.TenantId
            );
        }

        // 2. Clear Tenant.IsSuspended
        var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, ct);
        if (tenant != null && tenant.IsSuspended)
        {
            tenant.Reactivate();
            _tenantRepository.Update(tenant);
        }

        // 3. Cascade reactivation to descendants ONLY if they were suspended because of this parent
        //    Safety guard: independently suspended children (e.g., abuse, billing) stay suspended
        //    Catches BOTH "ParentSuspended" (from suspend) AND "ParentCanceled" (from cancel+re-subscribe)
        var parentCausedTypes = new HashSet<string> { "ParentSuspended", "ParentCanceled" };
        var descendantIds = await _tenantRepository.GetDescendantIdsAsync(@event.TenantId, ct);
        if (descendantIds.Count > 0)
        {
            var reactivatedTenantIds = new HashSet<Guid>();
            foreach (var childId in descendantIds)
            {
                var child = await _tenantRepository.GetByIdAsync(childId, ct);
                if (
                    child != null
                    && child.IsSuspended
                    && parentCausedTypes.Contains(child.SuspensionType ?? "")
                )
                {
                    child.Reactivate();
                    _tenantRepository.Update(child);
                    reactivatedTenantIds.Add(childId);
                }
            }

            if (reactivatedTenantIds.Count > 0)
            {
                // Reactivate admins ONLY for tenants that were actually reactivated
                var (childAdmins, _) = await _adminRepository.GetPagedAsync(
                    page: 1,
                    pageSize: int.MaxValue, // H2: no artificial ceiling
                    isActive: false,
                    accessibleTenantIds: reactivatedTenantIds.ToArray(),
                    ct: ct
                );

                if (childAdmins.Count > 0)
                {
                    var childAdminIds = childAdmins.Select(a => a.Id).ToList();
                    var childAffected = await _adminRepository.BulkUpdateStatusAsync(
                        ids: childAdminIds,
                        isActive: true,
                        deactivationReasonFilter: "SubscriptionSuspended", // H1: only reactivate subscription-deactivated admins
                        ct: ct
                    );

                    _logger.LogInformation(
                        "Cascade: Reactivated {Count} admins across {DescendantCount} descendant tenants of Tenant {TenantId}.",
                        childAffected,
                        reactivatedTenantIds.Count,
                        @event.TenantId
                    );
                }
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
