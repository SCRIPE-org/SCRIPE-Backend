using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Subscriptions.ResumeSubscription;

/// <summary>Resume a previously suspended subscription, or restore from a downgraded fallback plan.</summary>
/// <summary>
/// Represents the ResumeSubscriptionCommand type.
/// </summary>
public sealed record ResumeSubscriptionCommand(
    string TenantId,
    SubscriptionType? OverrideType = null
) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.activated";
}
