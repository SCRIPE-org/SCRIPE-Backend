using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

/// <summary>Assign an edition to a tenant (first-time).</summary>
public sealed record AssignEditionCommand(
    string TenantId,
    string EditionId,
    SubscriptionType? Type,
    DateTime? EndDate,
    ExpiryBehavior ExpiryBehavior = ExpiryBehavior.Fallback,
    Currency Currency = Currency.USD,
    string? PromoCode = null,
    string? PromotionId = null,
    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default false — paid editions require checkout completion (GAP-03).
    /// </summary>
    bool SkipPayment = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string RequiredFeatureName => "Entitlements.Subscriptions.Enabled";
    public string WebhookEventType => "subscription.created";
}

/// <summary>
/// Assign an edition to a self-service tenant during signup.
/// Same business logic as AssignEditionCommand but WITHOUT IRequireFeature,
/// since the tenant has no subscription yet (chicken-and-egg).
/// </summary>
public sealed record AssignEditionSelfServiceCommand(
    string TenantId,
    string EditionId,
    Currency Currency = Currency.USD,
    string? PromoCode = null
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.created";
}

/// <summary>Change a tenant's base edition to a different one.</summary>
public sealed record ChangeEditionCommand(
    string TenantId,
    string NewEditionId,
    SubscriptionType NewType,
    ExpiryBehavior ExpiryBehavior = ExpiryBehavior.Fallback, // G3: configurable expiry behavior
    Currency? Currency = null,
    string? PromoCode = null,
    string? PromotionId = null,
    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default false — paid editions require checkout completion.
    /// </summary>
    bool SkipPayment = false
) : ICommand, IInvalidatesCache, IWebhookEmitterDynamic
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    // Upgrade vs downgrade is determined by handler at runtime — default to "upgraded"
    // The handler can override via direct DispatchAsync if needed
    public string ResolveWebhookEventType() => "subscription.upgraded";
}

/// <summary>Renew (extend) the current subscription period.</summary>
public sealed record RenewSubscriptionCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.renewed";
}

/// <summary>Convert a trial subscription into a real (paid) plan.</summary>
public sealed record ConvertTrialCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.trial_converted";
}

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

/// <summary>Resume a previously suspended subscription, or restore from a downgraded fallback plan.</summary>
public sealed record ResumeSubscriptionCommand(
    string TenantId,
    SubscriptionType? OverrideType = null
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.activated";
}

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

/// <summary>Revoke (cancel) a subscription by its ID.</summary>
public sealed record RevokeSubscriptionCommand(string SubscriptionId) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.revoked";
}

/// <summary>Re-sync tenant permissions from their current edition (data backfill).</summary>
public sealed record ResyncTenantPermissionsCommand(string TenantId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Permissions:", "Features:"];
}
