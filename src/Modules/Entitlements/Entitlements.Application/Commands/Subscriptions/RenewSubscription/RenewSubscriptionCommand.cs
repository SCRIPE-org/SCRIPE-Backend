using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Subscriptions.RenewSubscription;

/// <summary>Renew (extend) the current subscription period.</summary>
/// <summary>
/// Represents the RenewSubscriptionCommand type.
/// </summary>
public sealed record RenewSubscriptionCommand(
    string TenantId,
    SubscriptionType NewType,
    string? IdempotencyKey = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        Core.Application.Idempotency.IIdempotentCommand{
    public string? IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.renewed";
}
