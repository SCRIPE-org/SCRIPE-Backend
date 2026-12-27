using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.ChangeCustomerAccountPlan;

/// <summary>
/// Change a customer account's subscription to a different plan (upgrade/downgrade).
/// Cancels the current subscription and creates a new one on the target plan.
/// Stripe-ready: In Phase 10, this will trigger Stripe proration via the webhook.
/// </summary>
public sealed record ChangeCustomerAccountPlanCommand(
    string CurrentSubscriptionId,
    string TenantId,
    string NewTenantPlanId,
    string BillingCycle,
    string? Reason = null
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["CustomerAccountSubscriptions:"];
    public string WebhookEventType => "customer_account_subscription.plan_changed";
}
