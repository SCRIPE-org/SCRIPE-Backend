using Core.Application.Events;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles SubscriptionSuspendedEvent emitted by the Entitlements module.
/// Deactivates ALL tenant admins when the subscription is suspended,
/// preventing them from logging in until the subscription is resumed.
/// </summary>
public sealed class SubscriptionSuspendedEventHandler
    : IDomainEventHandler<SubscriptionSuspendedEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionSuspendedEventHandler> _logger;

    public SubscriptionSuspendedEventHandler(
        IAdminRepository adminRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionSuspendedEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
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
            "SubscriptionSuspendedEvent received for Tenant {TenantId}. Deactivating all admins. Reason: {Reason}",
            @event.TenantId,
            @event.Reason
        );

        // Get all admins for this tenant and deactivate them
        var (admins, _) = await _adminRepository.GetPagedAsync(
            page: 1,
            pageSize: 10000, // Get all admins (practical limit)
            isActive: true,
            accessibleTenantIds: new[] { @event.TenantId },
            ct: ct
        );

        if (admins.Count == 0)
        {
            _logger.LogInformation(
                "No active admins found for Tenant {TenantId} during suspension.",
                @event.TenantId
            );
            return;
        }

        var adminIds = admins.Select(a => a.Id).ToList();
        var affected = await _adminRepository.BulkUpdateStatusAsync(
            ids: adminIds,
            isActive: false,
            ct: ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Deactivated {Count} admins for Tenant {TenantId} due to subscription suspension.",
            affected,
            @event.TenantId
        );
    }
}

/// <summary>
/// Handles SubscriptionCanceledEvent emitted by the Entitlements module.
/// Deactivates ALL tenant admins when the subscription is canceled.
/// Canceled tenants cannot resume — they must create a new subscription.
/// </summary>
public sealed class SubscriptionCanceledEventHandler
    : IDomainEventHandler<SubscriptionCanceledEvent>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionCanceledEventHandler> _logger;

    public SubscriptionCanceledEventHandler(
        IAdminRepository adminRepository,
        IUnitOfWork unitOfWork,
        ILogger<SubscriptionCanceledEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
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

        // Get all admins for this tenant (active or not) and deactivate them
        var (admins, _) = await _adminRepository.GetPagedAsync(
            page: 1,
            pageSize: 10000,
            accessibleTenantIds: new[] { @event.TenantId },
            ct: ct
        );

        if (admins.Count == 0)
        {
            _logger.LogInformation(
                "No admins found for Tenant {TenantId} during cancellation.",
                @event.TenantId
            );
            return;
        }

        var adminIds = admins.Select(a => a.Id).ToList();
        var affected = await _adminRepository.BulkUpdateStatusAsync(
            ids: adminIds,
            isActive: false,
            ct: ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Deactivated {Count} admins for Tenant {TenantId} due to subscription cancellation.",
            affected,
            @event.TenantId
        );
    }
}
