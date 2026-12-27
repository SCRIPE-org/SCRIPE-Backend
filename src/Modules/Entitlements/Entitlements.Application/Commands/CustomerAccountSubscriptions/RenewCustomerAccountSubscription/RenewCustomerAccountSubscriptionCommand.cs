using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.RenewCustomerAccountSubscription;

/// <summary>
/// Manually renew a customer account subscription (extends ExpiresAt by one billing cycle).
/// Typically used for operator-managed renewals; Stripe Connect handles automatic renewals in Phase 10.
/// </summary>
public sealed record RenewCustomerAccountSubscriptionCommand(string Id, string TenantId)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["CustomerAccountSubscriptions:"];
    public string WebhookEventType => "customer_account_subscription.renewed";
}
