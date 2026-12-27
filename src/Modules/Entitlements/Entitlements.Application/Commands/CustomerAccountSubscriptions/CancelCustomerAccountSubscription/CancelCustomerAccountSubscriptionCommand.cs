using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.CustomerAccountSubscriptions.CancelCustomerAccountSubscription;

/// <summary>Cancel a customer account subscription (sets status to Cancelled).</summary>
/// <summary>
/// Represents the CancelCustomerAccountSubscriptionCommand type.
/// </summary>
public sealed record CancelCustomerAccountSubscriptionCommand(
    string Id,
    string TenantId,
    string? Reason = null
) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["CustomerAccountSubscriptions:"];
    public string WebhookEventType => "customer_account_subscription.cancelled";
}
