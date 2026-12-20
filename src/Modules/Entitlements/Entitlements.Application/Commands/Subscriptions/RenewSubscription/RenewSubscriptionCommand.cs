using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Entitlements.Domain.Entities;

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
        Core.Application.Idempotency.IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.renewed";
}
