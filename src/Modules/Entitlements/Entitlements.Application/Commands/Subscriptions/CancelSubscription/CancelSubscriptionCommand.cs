using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Subscriptions.CancelSubscription;

/// <summary>Cancel a subscription. UseFallback=true auto-downgrades to fallback edition.</summary>
public sealed record CancelSubscriptionCommand(
    string TenantId,
    string? Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.cancelled";
}
