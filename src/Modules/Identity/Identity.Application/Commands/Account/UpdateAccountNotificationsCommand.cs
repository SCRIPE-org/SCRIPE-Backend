using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/notifications.
/// Persists channel preferences and Quiet Hours directly into <see cref="INotificationPreferenceRepository"/>.
/// </summary>
/// <param name="Payload">Notification preference update payload.</param>
public sealed record UpdateAccountNotificationsCommand(UpdateAccountNotificationsRequest Payload)
    : ICommand<AccountNotificationsDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for notification preferences.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when notification preferences are updated.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountNotifications:", "Notifications:"];
}
