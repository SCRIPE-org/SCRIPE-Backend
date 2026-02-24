using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionChangedEvent emitted by the Entitlements module.
/// Updates the tenant's permissions in the Identity module based on the new subscription.
/// </summary>
public sealed class SubscriptionChangedEventHandler : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ITenantPermissionManager _tenantPermissionManager;
    private readonly ILogger<SubscriptionChangedEventHandler> _logger;

    public SubscriptionChangedEventHandler(
        ITenantPermissionManager tenantPermissionManager,
        ILogger<SubscriptionChangedEventHandler> logger
    )
    {
        _tenantPermissionManager = tenantPermissionManager;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var @event = notification.Event;

        _logger.LogInformation(
            "Handling SubscriptionChangedEvent for Tenant {TenantId}. EditionId: {EditionId}",
            @event.TenantId,
            @event.EditionId
        );

        try
        {
            var enabledModules = @event
                .EffectiveFeatures.Where(kvp => kvp.Value?.ToLower() == "true")
                .Select(kvp => kvp.Key)
                .ToList();

            var result = await _tenantPermissionManager.SyncPermissionsForModulesAsync(
                @event.TenantId,
                enabledModules,
                Guid.Empty, // System action
                cancellationToken
            );

            _logger.LogInformation(
                "Successfully updated permissions for Tenant {TenantId} based on new subscription. Added: {Added}, Removed: {Removed}",
                @event.TenantId,
                result.Added,
                result.Removed
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating permissions for Tenant {TenantId} during SubscriptionChangedEvent processing.",
                @event.TenantId
            );

            // Re-throw to let MediatR or the outbox handle it, depending on the architecture
            throw;
        }
    }
}
