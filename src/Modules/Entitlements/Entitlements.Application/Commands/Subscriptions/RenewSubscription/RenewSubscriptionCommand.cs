using Entitlements.Application.Commands.Subscriptions.RenewSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Subscriptions.RenewSubscription;

/// <summary>Renew (extend) the current subscription period.</summary>
/// <summary>
/// Represents the RenewSubscriptionCommand type.
/// </summary>
public sealed record RenewSubscriptionCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.renewed";
}
