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

    public SubscriptionExpiredEventHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ILogger<SubscriptionExpiredEventHandler> logger
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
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
            // 1. Deactivate all active admins for this tenant
            var (admins, _) = await _adminRepository.GetPagedAsync(
                page: 1,
                pageSize: 10000,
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
                    ct: cancellationToken
                );

                _logger.LogWarning(
                    "Deactivated {Count} admins for Tenant {TenantId} due to subscription expiration.",
                    affected,
                    @event.TenantId
                );
            }

            // 2. Suspend the tenant
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            if (tenant != null && !tenant.IsSuspended)
            {
                tenant.Suspend(@event.Reason ?? "Subscription expired.");
                _tenantRepository.Update(tenant);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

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
