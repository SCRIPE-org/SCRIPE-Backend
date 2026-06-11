using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Subscriptions.SuspendSubscription;

/// <summary>Suspend a subscription (admin action). UseFallback=true auto-downgrades to fallback edition.</summary>
public sealed record SuspendSubscriptionCommand(
    string TenantId,
    string Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "tenant.suspended";
}
