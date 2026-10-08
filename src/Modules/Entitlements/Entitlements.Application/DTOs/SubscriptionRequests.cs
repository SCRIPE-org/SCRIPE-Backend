
using System.ComponentModel.DataAnnotations;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Request body for assigning an edition to a tenant.</summary>
/// <summary>
/// Represents the AssignEditionRequest type.
/// </summary>
public sealed record AssignEditionRequest
{
    [Required]
    public string EditionId { get; init; } = string.Empty;

    /// <summary>Type of subscription (Lifetime, Monthly, Yearly, Trial). Null = auto-resolve from edition.</summary>
    public SubscriptionType? Type { get; init; }

    /// <summary>Optional end date for trials or limited subscriptions.</summary>
    public DateTime? EndDate { get; init; }

    /// <summary>What happens on expiry (Fallback or Suspend). Default: Fallback.</summary>
    public ExpiryBehavior ExpiryBehavior { get; init; } = ExpiryBehavior.Fallback;

    /// <summary>Billing currency for this subscription. Default: USD.</summary>
    public Currency Currency { get; init; } = Currency.USD;

    /// <summary>Optional promo code to apply a discount at subscription time.</summary>
    public string? PromoCode { get; init; }

    /// <summary>Optional promotion ID (for auto-applied promotions selected from UI).</summary>
    public string? PromotionId { get; init; }

    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default: false â€” paid editions require checkout completion.
    /// </summary>
    public bool SkipPayment { get; init; } = false;
}

/// <summary>Request body for changing a tenant's edition.</summary>
/// <summary>
/// Represents the ChangeEditionRequest type.
/// </summary>
public sealed record ChangeEditionRequest
{
    /// <summary>Encrypted Edition ID to switch to.</summary>
    [Required]
    public string EditionId { get; init; } = string.Empty;

    /// <summary>Type of subscription for the new edition (Monthly, Yearly, Trial, Lifetime).</summary>
    public SubscriptionType Type { get; init; } = SubscriptionType.Lifetime;

    /// <summary>What happens on expiry (Fallback or Suspend). Default: Fallback.</summary>
    public ExpiryBehavior ExpiryBehavior { get; init; } = ExpiryBehavior.Fallback;

    /// <summary>Optional currency override. If null, keeps the current subscription currency.</summary>
    public Currency? Currency { get; init; }

    /// <summary>Optional promo code to apply a discount at subscription time.</summary>
    public string? PromoCode { get; init; }

    /// <summary>Optional promotion ID (for auto-applied promotions selected from UI).</summary>
    public string? PromotionId { get; init; }

    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default: false â€” paid editions require checkout completion.
    /// </summary>
    public bool SkipPayment { get; init; } = false;
}

/// <summary>Request body for renewing a subscription.</summary>
/// <summary>
/// Represents the RenewSubscriptionRequest type.
/// </summary>
public sealed record RenewSubscriptionRequest
{
    /// <summary>New billing cycle type (Monthly, Yearly, or Lifetime to remove end date).</summary>
    public SubscriptionType Type { get; init; } = SubscriptionType.Monthly;
}

/// <summary>Request body for converting a trial to a real plan.</summary>
/// <summary>
/// Represents the ConvertTrialRequest type.
/// </summary>
public sealed record ConvertTrialRequest
{
    /// <summary>Target billing cycle type (Monthly, Yearly, or Lifetime). Cannot be Trial.</summary>
    [Required]
    public SubscriptionType Type { get; init; } = SubscriptionType.Monthly;
}

/// <summary>Request body for suspending a subscription.</summary>
/// <summary>
/// Represents the SuspendSubscriptionRequest type.
/// </summary>
public sealed record SuspendSubscriptionRequest
{
    /// <summary>Reason for suspension (e.g. "Payment fraud", "Terms violation").</summary>
    [Required]
    [MinLength(3)]
    public string Reason { get; init; } = string.Empty;

    /// <summary>If true, downgrade to fallback edition instead of full suspend (if available).</summary>
    public bool UseFallback { get; init; } = false;

    /// <summary>Refund type to apply: None, Full, or ProRata.</summary>
    public RefundType RefundType { get; init; } = RefundType.None;

    /// <summary>Optional custom refund amount (used when RefundType = ProRata). If null, auto-calculates pro-rata.</summary>
    public decimal? CustomRefundAmount { get; init; }
}

/// <summary>Request body for canceling a subscription.</summary>
/// <summary>
/// Represents the CancelSubscriptionRequest type.
/// </summary>
public sealed record CancelSubscriptionRequest
{
    /// <summary>Optional reason for cancellation.</summary>
    public string? Reason { get; init; }

    /// <summary>If true, downgrade to fallback edition instead of full cancel (if available).</summary>
    public bool UseFallback { get; init; } = false;

    /// <summary>Refund type to apply: None, Full, or ProRata.</summary>
    public RefundType RefundType { get; init; } = RefundType.None;

    /// <summary>Optional custom refund amount (used when RefundType = ProRata). If null, auto-calculates pro-rata.</summary>
    public decimal? CustomRefundAmount { get; init; }
}

/// <summary>Request body for resuming/restoring a subscription.</summary>
/// <summary>
/// Represents the ResumeSubscriptionRequest type.
/// </summary>
public sealed record ResumeSubscriptionRequest
{
    /// <summary>Optional billing cycle override when restoring from downgrade (Monthly, Yearly, Lifetime).</summary>
    public SubscriptionType? Type { get; init; }
}
