using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Entitlements.Domain.Entities;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Subscriptions.RevokeSubscription;

/// <summary>Revoke (cancel) a subscription by its ID.</summary>
/// <summary>
/// Represents the RevokeSubscriptionCommand type.
/// </summary>
public sealed record RevokeSubscriptionCommand(string SubscriptionId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.revoked";
}
