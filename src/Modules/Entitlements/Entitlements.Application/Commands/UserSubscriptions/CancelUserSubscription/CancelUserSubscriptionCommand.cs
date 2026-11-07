using Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.UserSubscriptions.CancelUserSubscription;

/// <summary>Cancel a user subscription (sets status to Cancelled).</summary>
/// <summary>
/// Represents the CancelUserSubscriptionCommand type.
/// </summary>
public sealed record CancelUserSubscriptionCommand(
    string Id,
    string TenantId,
    string? Reason = null
) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
    public string WebhookEventType => "user_subscription.cancelled";
}
