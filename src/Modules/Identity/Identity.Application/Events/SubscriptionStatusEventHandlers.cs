using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles SubscriptionSuspendedEvent emitted by the Entitlements module.
/// Deactivates ALL tenant admins AND sets the Tenant.IsSuspended flag,
/// preventing them from logging in until the subscription is resumed.
/// </summary>
public sealed class SubscriptionSuspendedEventHandler
    : IDomainEventHandler<SubscriptionSuspendedEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionSuspendedEventHandler> _logger;

    public SubscriptionSuspendedEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionSuspendedEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionSuspendedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

        _logger.LogWarning(
            "SubscriptionSuspendedEvent received for Tenant {TenantId}. Deactivating all admins and suspending tenant. Reason: {Reason}",
            @event.TenantId,
            @event.Reason
        );

        // 1. Deactivate all active admins for this tenant
        var (admins, _) = await _adminRepository.GetPagedAsync(
            page: 1,
            pageSize: int.MaxValue, // H2: no artificial ceiling
            isActive: true,
            accessibleTenantIds: new[] { @event.TenantId },
            ct: ct
        );

        if (admins.Count > 0)
        {
            var adminIds = admins.Select(a => a.Id).ToList();
            var affected = await _adminRepository.BulkUpdateStatusAsync(
                ids: adminIds,
                isActive: false,
                deactivationReason: "SubscriptionSuspended", // H1: track reason
                ct: ct
            );

            _logger.LogWarning(
                "Deactivated {Count} admins for Tenant {TenantId} due to subscription suspension.",
                affected,
                @event.TenantId
            );
        }

        // 2. Set Tenant.IsSuspended = true with reason
        var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, ct);
        if (tenant != null && !tenant.IsSuspended)
        {
            tenant.Suspend(@event.Reason ?? "Subscription suspended.");
            _tenantRepository.Update(tenant);
        }

        // 3. Cascade suspension to ALL descendant tenants
        var descendantIds = await _tenantRepository.GetDescendantIdsAsync(@event.TenantId, ct);
        if (descendantIds.Count > 0)
        {
            foreach (var childId in descendantIds)
            {
                var child = await _tenantRepository.GetByIdAsync(childId, ct);
                if (child != null && !child.IsSuspended)
                {
                    child.Suspend("Parent tenant suspended.", "ParentSuspended");
                    _tenantRepository.Update(child);
                }
            }

            // Deactivate all admins across all descendant tenants
            var (childAdmins, _) = await _adminRepository.GetPagedAsync(
                page: 1,
                pageSize: int.MaxValue, // H2: no artificial ceiling
                isActive: true,
                accessibleTenantIds: descendantIds.ToArray(),
                ct: ct
            );

            if (childAdmins.Count > 0)
            {
                var childAdminIds = childAdmins.Select(a => a.Id).ToList();
                var childAffected = await _adminRepository.BulkUpdateStatusAsync(
                    ids: childAdminIds,
                    isActive: false,
                    deactivationReason: "SubscriptionSuspended", // H1: track reason
                    ct: ct
                );

                _logger.LogWarning(
                    "Cascade: Deactivated {Count} admins across {DescendantCount} descendant tenants of Tenant {TenantId}.",
                    childAffected,
                    descendantIds.Count,
                    @event.TenantId
                );
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }
}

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

    public SubscriptionResumedEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionResumedEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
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
    }
}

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

    public SubscriptionCanceledEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionCanceledEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionCanceledEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;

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
        var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, ct);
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
    }
}
