using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Events;
using Identity.Domain.Events;

namespace Identity.Application.Events;

/// <summary>
/// Handles DeviceRevokedEvent by marking the owning account's already-issued access tokens as
/// revoked (see IAccountRevocationCache). Without this, revoking a device only stopped its
/// refresh token from being renewed — the access token already in that device's hands stayed
/// valid for its full remaining lifetime with no per-request check to catch it.
/// </summary>
public sealed class DeviceRevokedEventHandler : IDomainEventHandler<DeviceRevokedEvent>
{
    private readonly IAccountRevocationCache _revocationCache;
    private readonly IAuditHubSubscriptionRegistry _auditHubSubscriptions;

    public DeviceRevokedEventHandler(
        IAccountRevocationCache revocationCache,
        IAuditHubSubscriptionRegistry auditHubSubscriptions
    )
    {
        _revocationCache = revocationCache;
        _auditHubSubscriptions = auditHubSubscriptions;
    }

    public async Task Handle(
        DomainEventNotification<DeviceRevokedEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        var accountId = @event.UserId ?? @event.CustomerAccountId;

        if (accountId.HasValue)
        {
            if (@event.UserId.HasValue)
            {
                _auditHubSubscriptions.RequestUserRevocation(@event.UserId.Value);
            }

            await _revocationCache.MarkRevokedAsync(accountId.Value, ct);
        }
    }
}
