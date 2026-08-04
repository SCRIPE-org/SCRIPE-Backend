using Core.Application.Abstractions;
using Core.Application.Events;
using Identity.Domain.Events;
using AstraFlow.Mediator;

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

    public DeviceRevokedEventHandler(IAccountRevocationCache revocationCache)
    {
        _revocationCache = revocationCache;
    }

    public Task Handle(DomainEventNotification<DeviceRevokedEvent> notification, CancellationToken ct)
    {
        var @event = notification.Event;
        var accountId = @event.AdminId ?? @event.UserId;

        if (accountId.HasValue)
        {
            _revocationCache.MarkRevoked(accountId.Value);
        }

        return Task.CompletedTask;
    }
}
