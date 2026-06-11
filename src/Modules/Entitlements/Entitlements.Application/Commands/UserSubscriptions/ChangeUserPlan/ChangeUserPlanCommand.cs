using Entitlements.Application.Commands.UserSubscriptions.ChangeUserPlan;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.UserSubscriptions.ChangeUserPlan;

/// <summary>
/// Change a user's subscription to a different plan (upgrade/downgrade).
/// Cancels the current subscription and creates a new one on the target plan.
/// Stripe-ready: In Phase 10, this will trigger Stripe proration via the webhook.
/// </summary>
public sealed record ChangeUserPlanCommand(
    string CurrentSubscriptionId,
    string TenantId,
    string NewTenantPlanId,
    string BillingCycle,
    string? Reason = null
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
    public string WebhookEventType => "user_subscription.plan_changed";
}
