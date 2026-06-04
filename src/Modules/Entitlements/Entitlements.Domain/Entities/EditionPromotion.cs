using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Promotional pricing for editions — Stripe-style Coupon + Promotion Code pattern.
/// Each promotion defines a discount that can be auto-applied or require a promo code.
///
/// Examples:
///   - "LAUNCH50" → 50% off for 90 days on Professional edition
///   - "BF2026"   → $10 off monthly, Black Friday, max 1000 redemptions
///   - Auto-applied → 20% off yearly for all new signups (no code needed)
///
/// Existing subscribers are unaffected. Promotions apply at subscription creation time.
/// </summary>
public class EditionPromotion : AuditableEntity<Guid>
{
    // ── Identity ──

    /// <summary>The edition this promotion applies to.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Internal name for this promotion (e.g., "Launch Offer", "Black Friday 2026").</summary>
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description visible to admins.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    // ── Discount Configuration ──

    /// <summary>Type of discount: Percentage or FixedAmount.</summary>
    public PromotionType Type { get; set; }

    /// <summary>
    /// Discount value: 50 = "50% off" (Percentage) or 10.00 = "$10 off" (FixedAmount).
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountValue { get; set; }

    /// <summary>Required when Type=FixedAmount. The currency of the fixed discount.</summary>
    public Currency? DiscountCurrency { get; set; }

    // ── Duration (like Google's "3 months at 50% off") ──

    /// <summary>
    /// How many days the discount lasts after applying. 0 = forever (one-time discount at signup).
    /// E.g., 90 = "50% off for first 90 days".
    /// </summary>
    public int DurationDays { get; set; }

    /// <summary>
    /// Optional: restrict to a specific billing cycle. Null = all cycles.
    /// E.g., "Only applicable to Yearly subscriptions."
    /// </summary>
    public BillingCycle? ApplicableCycle { get; set; }

    // ── Promo Code (Stripe Promotion Codes) ──

    /// <summary>
    /// Customer-facing promo code. Null = no code (auto-applied promotion).
    /// E.g., "LAUNCH50", "BF2026".
    /// </summary>
    [MaxLength(50)]
    public string? PromoCode { get; set; }

    /// <summary>If true, customer must enter the code to receive the discount.</summary>
    public bool RequiresCode { get; set; }

    // ── Validity Constraints ──

    /// <summary>Promotion is valid starting from this date. Null = immediately.</summary>
    public DateTime? ValidFrom { get; set; }

    /// <summary>Promotion expires after this date. Null = never expires.</summary>
    public DateTime? ValidUntil { get; set; }

    /// <summary>Maximum number of times this promotion can be redeemed. Null = unlimited.</summary>
    public int? MaxRedemptions { get; set; }

    /// <summary>Current number of times this promotion has been redeemed.</summary>
    public int CurrentRedemptions { get; set; }

    /// <summary>If true, only first-time subscribers can use this promotion (Stripe's first_time_order).</summary>
    public bool FirstTimeOnly { get; set; }

    /// <summary>Whether this promotion is currently active.</summary>
    public new bool IsActive { get; set; } = true;

    // ── Navigation ──
    public Edition Edition { get; set; } = null!;
}

/// <summary>Type of promotional discount.</summary>
public enum PromotionType
{
    /// <summary>Percentage off (e.g., 50% off).</summary>
    Percentage = 1,

    /// <summary>Fixed amount off (e.g., $10 off).</summary>
    FixedAmount = 2,
}
