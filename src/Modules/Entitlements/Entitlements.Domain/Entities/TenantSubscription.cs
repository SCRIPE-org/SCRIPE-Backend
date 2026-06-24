using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Links a tenant to an edition (plan). Phase 1 uses Base + Active only.
/// Phase 2 extends to Trial, AddOn, and full lifecycle statuses.
/// </summary>
public class TenantSubscription : AuditableEntity<Guid>
{
    /// <summary>The tenant that owns this subscription.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The edition (plan) this subscription is for.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Base (primary), Trial, or AddOn.</summary>
    public SubscriptionType Type { get; set; }

    /// <summary>Current status of this subscription.</summary>
    public SubscriptionStatus Status { get; set; }

    /// <summary>When this subscription started.</summary>
    public DateTime StartDate { get; set; }

    /// <summary>When this subscription ends (null = indefinite).</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>Phase 2: When the trial period expires.</summary>
    public DateTime? TrialEndsAt { get; set; }

    /// <summary>Phase 2: Grace period end after trial/payment failure.</summary>
    public DateTime? GracePeriodEndsAt { get; set; }

    /// <summary>What happens when this subscription expires. Default = use fallback if available.</summary>
    public ExpiryBehavior ExpiryBehavior { get; set; } = ExpiryBehavior.Fallback;

    // ── Downgrade Tracking ──

    /// <summary>If this is a fallback/downgrade sub, the original edition ID.</summary>
    public Guid? DowngradedFromEditionId { get; set; }

    /// <summary>Original subscription type before downgrade (Monthly, Yearly, etc.).</summary>
    public SubscriptionType? DowngradedFromType { get; set; }

    /// <summary>Original subscription end date before downgrade.</summary>
    public DateTime? DowngradedFromEndDate { get; set; }

    /// <summary>When the downgrade occurred.</summary>
    public DateTime? DowngradedAt { get; set; }

    // ── Suspension ──

    /// <summary>Human-readable reason for suspension (e.g. "Late payment", "TOS violation").</summary>
    [MaxLength(500)]
    public string? SuspensionReason { get; set; }

    // ── Pricing ──

    /// <summary>Billing currency for this subscription.</summary>
    public Currency Currency { get; set; } = Currency.USD;

    /// <summary>Edition base price in the subscription currency (locked at subscription time).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseAmount { get; set; }

    /// <summary>Sum of all override cost adjustments, converted to subscription currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal AdjustmentAmount { get; set; }

    /// <summary>Final billed amount = BaseAmount + AdjustmentAmount.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    /// <summary>TotalAmount converted to USD at subscription time. Used for dashboard normalization.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmountUsd { get; set; }

    /// <summary>Exchange rate from subscription Currency → USD at time of creation. Audit trail.</summary>
    [Column(TypeName = "decimal(18,6)")]
    public decimal ExchangeRateToUsd { get; set; } = 1.0m;

    // ── Custom / Negotiated Pricing ──

    /// <summary>
    /// True when an admin set a custom negotiated price at lead conversion (enterprise deal).
    /// When true, TotalAmount reflects the negotiated amount, not the standard catalog price.
    /// </summary>
    public bool IsCustomPrice { get; set; }

    /// <summary>
    /// The admin-negotiated deal amount in the subscription currency.
    /// Null = not a custom-priced deal (standard catalog pricing applies).
    /// Only meaningful when IsCustomPrice = true.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? NegotiatedAmount { get; set; }


    /// <summary>ID of the promotion applied at subscription time (null = no promotion).</summary>
    public Guid? AppliedPromotionId { get; set; }

    /// <summary>Promo code used (internal audit trail only — NEVER exposed to frontend).</summary>
    [MaxLength(50)]
    public string? AppliedPromoCode { get; set; }

    /// <summary>Promotion name at time of application (denormalized for display — safe to expose).</summary>
    [MaxLength(200)]
    public string? AppliedPromotionName { get; set; }

    /// <summary>Discount amount from promotion (already factored into TotalAmount).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal PromotionDiscount { get; set; }

    // ── Payment Gateway Integration ──

    /// <summary>Which payment gateway manages this subscription (Stripe, PayPal, Paymob, Manual).</summary>
    public PaymentGatewayType PaymentGateway { get; set; } = PaymentGatewayType.Stripe;

    /// <summary>Gateway customer ID (e.g., Stripe cus_xxx, PayPal payer_id, Paymob token).</summary>
    [MaxLength(255)]
    public string? GatewayCustomerId { get; set; }

    /// <summary>Gateway subscription ID (e.g., Stripe sub_xxx, PayPal I-xxx).</summary>
    [MaxLength(255)]
    public string? GatewaySubscriptionId { get; set; }

    /// <summary>
    /// The hosted checkout session ID (e.g., Stripe cs_xxx) that is expected to pay for
    /// this subscription while it is PendingPayment.
    ///
    /// Self-service signup correlation key (R9): the signupRef is NEVER sent to the gateway;
    /// the webhook matches the incoming session ID against this value instead. Also the
    /// stale-session guard (R3): a completed session that does NOT match is a stray —
    /// its gateway subscription is canceled and an alert raised.
    ///
    /// Cleared once the subscription activates. Used by the reconciliation sweep to
    /// recover completed checkouts when webhooks were down (R1).
    /// </summary>
    [MaxLength(255)]
    public string? GatewayCheckoutSessionId { get; set; }

    /// <summary>
    /// A1: When the promotional discount expires (calculated from DurationDays at assignment time).
    /// Null = promotion lasts forever (DurationDays=0 or no promo applied).
    /// After this date, renewals should NOT carry forward the discount.
    /// </summary>
    public DateTime? PromotionExpiresAt { get; set; }

    // ── Refund Tracking ──

    /// <summary>Type of refund applied (None, Full, ProRata).</summary>
    public RefundType RefundType { get; set; } = RefundType.None;

    /// <summary>Refund amount in the subscription currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal RefundAmount { get; set; }

    /// <summary>When the refund was issued.</summary>
    public DateTime? RefundedAt { get; set; }

    /// <summary>Reason for the refund (mirrors cancel/suspend reason).</summary>
    [MaxLength(500)]
    public string? RefundReason { get; set; }


    // ── Navigation ──
    public virtual Edition Edition { get; set; } = null!;
    public virtual Edition? DowngradedFromEdition { get; set; }
    public virtual TrialSnapshot? TrialSnapshot { get; set; }

    // ── Concurrency ──

    /// <summary>
    /// E1: Optimistic concurrency stamp. Prevents race conditions
    /// (e.g. concurrent cancel + reconciliation) by detecting mid-air collisions.
    /// </summary>
    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
