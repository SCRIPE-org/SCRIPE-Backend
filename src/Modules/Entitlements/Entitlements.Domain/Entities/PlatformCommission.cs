// FENCE: Future Finance.PlatformCommissionRule — do NOT add new features. Migrate when Finance (Phase 8) is ready.
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Records a platform commission earned from a customer account subscription payment.
/// Created when a payment is processed through Stripe Connect with application_fee_amount.
/// Tracks the full financial split: gross → commission (platform) + net (tenant).
/// </summary>
public class PlatformCommission : AuditableEntity<Guid>
{
    // ── References ──

    /// <summary>The tenant whose customer made the payment.</summary>
    public Guid TenantId { get; set; }

    /// <summary>FK → CustomerAccountSubscription that generated this commission (nullable — a Connect
    /// payment_intent.succeeded event records a commission for ANY payment through a connected
    /// account; only the subset carrying scr_user_sub_id metadata is tied to a CustomerAccountSubscription).</summary>
    public Guid? CustomerAccountSubscriptionId { get; set; }

    /// <summary>FK → TenantStripeAccount (nullable for manual/non-Connect payments).</summary>
    public Guid? TenantStripeAccountId { get; set; }

    // ── Stripe IDs ──

    /// <summary>Stripe PaymentIntent ID (pi_xxx).</summary>
    [Required]
    [MaxLength(255)]
    public string StripePaymentIntentId { get; set; } = string.Empty;

    /// <summary>Stripe Transfer ID (tr_xxx) — platform's transfer record.</summary>
    [MaxLength(255)]
    public string? StripeTransferId { get; set; }

    /// <summary>Stripe Charge ID (ch_xxx).</summary>
    [MaxLength(255)]
    public string? StripeChargeId { get; set; }

    // ── Financials ──

    /// <summary>Full payment amount from the customer.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal GrossAmount { get; set; }

    /// <summary>Platform's commission cut (application_fee_amount).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal CommissionAmount { get; set; }

    /// <summary>Commission rate applied at time of payment (e.g. 0.15 for 15%).</summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal CommissionRate { get; set; }

    /// <summary>Net amount tenant receives (GrossAmount - CommissionAmount).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NetAmount { get; set; }

    /// <summary>ISO 4217 currency code (e.g. "usd", "eur").</summary>
    [Required]
    [MaxLength(3)]
    public string Currency { get; set; } = "usd";

    // ── Status ──

    /// <summary>Current lifecycle status of this commission.</summary>
    public CommissionStatus Status { get; set; } = CommissionStatus.Pending;

    /// <summary>When the commission was successfully collected.</summary>
    public DateTime? CollectedAt { get; set; }

    /// <summary>When the commission was refunded (full or partial).</summary>
    public DateTime? RefundedAt { get; set; }

    /// <summary>Amount refunded (supports partial refunds).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RefundedAmount { get; set; }

    // ── Navigation ──

    /// <summary>The customer account subscription that generated this commission (null if none).</summary>
    public virtual CustomerAccountSubscription? CustomerAccountSubscription { get; set; }

    /// <summary>The tenant's Stripe Connect account (nullable).</summary>
    public virtual TenantStripeAccount? TenantStripeAccount { get; set; }
}
