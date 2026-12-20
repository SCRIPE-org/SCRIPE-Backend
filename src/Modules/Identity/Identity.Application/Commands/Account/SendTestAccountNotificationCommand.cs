using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/notifications/test.
/// Triggers a live SignalR notification + Bell badge increment + HTML email queue dispatch.
/// </summary>
/// <param name="Category">Optional target notification category.</param>
public sealed record SendTestAccountNotificationCommand(string? Category = "Security")
    : ICommand<AccountNotificationsDto>,
        IIdempotentCommand,
        IRequireFeature,
        IInvalidatesCache,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the feature flag required to dispatch test notifications.</summary>
    public string RequiredFeatureName => "Identity.Notifications.Enabled";

    /// <summary>Gets the cache key prefixes invalidated when a test notification is sent.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountNotifications:", "Notifications:"];
}
