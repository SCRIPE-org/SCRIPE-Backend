using Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.UserSubscriptions.RenewUserSubscription;

/// <summary>
/// Manually renew a user subscription (extends ExpiresAt by one billing cycle).
/// Typically used for admin-managed renewals; Stripe Connect handles automatic renewals in Phase 10.
/// </summary>
public sealed record RenewUserSubscriptionCommand(string Id, string TenantId)
    : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
    public string WebhookEventType => "user_subscription.renewed";
}
