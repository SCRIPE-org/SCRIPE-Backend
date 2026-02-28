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
            pageSize: 10000,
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
            pageSize: 10000,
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
        if (tenant != null && !tenant.IsSuspended)
        {
            tenant.Suspend(@event.Reason ?? "Subscription canceled.", "Canceled");
            _tenantRepository.Update(tenant);
        }

        await _unitOfWork.SaveChangesAsync(ct);
    }
}
