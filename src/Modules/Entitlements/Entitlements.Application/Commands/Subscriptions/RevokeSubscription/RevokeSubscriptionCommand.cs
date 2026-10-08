using Entitlements.Application.Commands.Subscriptions.RevokeSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Subscriptions.RevokeSubscription;

/// <summary>Revoke (cancel) a subscription by its ID.</summary>
/// <summary>
/// Represents the RevokeSubscriptionCommand type.
/// </summary>
public sealed record RevokeSubscriptionCommand(string SubscriptionId) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.revoked";
}
