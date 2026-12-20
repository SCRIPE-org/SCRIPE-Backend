using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.UserSubscriptions.CreateUserSubscription;

/// <summary>Assign a user to a tenant plan (creates a new subscription).</summary>
/// <summary>
/// UserId carries the customer account ID. The user_subscription.created webhook
/// publishes this property by name, so the existing wire name must remain stable.
/// </summary>
public sealed record CreateUserSubscriptionCommand(
    string TenantId,
    string UserId,
    string TenantPlanId,
    string BillingCycle,
    bool IsAutoRenew,
    string? Notes,
    string? PromotionCode
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["UserSubscriptions:"];
    public string RequiredFeatureName => "Entitlements.UserSubscriptions.Enabled";
    public string WebhookEventType => "user_subscription.created";
}
