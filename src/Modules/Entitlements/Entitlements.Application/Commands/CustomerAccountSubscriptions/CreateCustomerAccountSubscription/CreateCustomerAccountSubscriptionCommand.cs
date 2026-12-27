using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.CreateCustomerAccountSubscription;

/// <summary>
/// Assign a customer account to a tenant plan. The current webhook reflects
/// CustomerAccountId as customerAccountId. Retained subscriptions require a
/// coordinated selector and payload cutover before switching to this contract.
/// </summary>
public sealed record CreateCustomerAccountSubscriptionCommand(
    string TenantId,
    string CustomerAccountId,
    string TenantPlanId,
    string BillingCycle,
    bool IsAutoRenew,
    string? Notes,
    string? PromotionCode
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["CustomerAccountSubscriptions:"];
    public string RequiredFeatureName => "Entitlements.CustomerAccountSubscriptions.Enabled";
    public string WebhookEventType => "customer_account_subscription.created";
}
