using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionExpiredEvent emitted by the Entitlements module.
/// Gracefully suspends the tenant by setting IsSuspended = true, locking out access.
/// </summary>
public sealed class SubscriptionExpiredEventHandler : IDomainEventHandler<SubscriptionExpiredEvent>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionExpiredEventHandler> _logger;

    public SubscriptionExpiredEventHandler(
        ITenantRepository tenantRepository,
        IIdentityUnitOfWork unitOfWork,
        ILogger<SubscriptionExpiredEventHandler> logger
    )
    {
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

        _logger.LogInformation(
            "Handling SubscriptionExpiredEvent for Tenant {TenantId}. Suspending tenant.",
            @event.TenantId
        );

        try
        {
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            if (tenant != null && !tenant.IsSuspended)
            {
                // Gracefully suspend the tenant. They can still technically login if
                // suspension allows read-only (based on app policy), or simply be blocked.
                tenant.Suspend("Subscription expired due to non-renewal or trial end.");
                _tenantRepository.Update(tenant);
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "Successfully suspended Tenant {TenantId} due to subscription expiration.",
                    @event.TenantId
                );
            }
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
