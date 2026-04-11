using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands;

/// <summary>Assign an edition to a tenant (first-time).</summary>
public sealed record AssignEditionCommand(
    string TenantId,
    string EditionId,
    SubscriptionType Type,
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
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string RequiredFeatureName => "Entitlements.Subscriptions.Enabled";
}

/// <summary>Change a tenant's base edition to a different one.</summary>
public sealed record ChangeEditionCommand(
    string TenantId,
    string NewEditionId,
    SubscriptionType NewType,
    ExpiryBehavior ExpiryBehavior = ExpiryBehavior.Fallback, // G3: configurable expiry behavior
    Currency? Currency = null,
    string? PromoCode = null,
    string? PromotionId = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Renew (extend) the current subscription period.</summary>
public sealed record RenewSubscriptionCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Convert a trial subscription into a real (paid) plan.</summary>
public sealed record ConvertTrialCommand(string TenantId, SubscriptionType NewType)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Suspend a subscription (admin action). UseFallback=true auto-downgrades to fallback edition.</summary>
public sealed record SuspendSubscriptionCommand(
    string TenantId,
    string Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Resume a previously suspended subscription, or restore from a downgraded fallback plan.</summary>
public sealed record ResumeSubscriptionCommand(
    string TenantId,
    SubscriptionType? OverrideType = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Cancel a subscription. UseFallback=true auto-downgrades to fallback edition.</summary>
public sealed record CancelSubscriptionCommand(
    string TenantId,
    string? Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Revoke (cancel) a subscription by its ID.</summary>
public sealed record RevokeSubscriptionCommand(string SubscriptionId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
}

/// <summary>Re-sync tenant permissions from their current edition (data backfill).</summary>
public sealed record ResyncTenantPermissionsCommand(string TenantId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Permissions:", "Features:"];
}
