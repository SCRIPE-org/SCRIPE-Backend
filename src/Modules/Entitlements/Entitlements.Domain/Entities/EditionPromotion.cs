using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Promotional pricing for editions â€” Stripe-style Coupon + Promotion Code pattern.
/// Each promotion defines a discount that can be auto-applied or require a promo code.
///
/// Examples:
///   - "LAUNCH50" â†’ 50% off for 90 days on Professional edition
///   - "BF2026"   â†’ $10 off monthly, Black Friday, max 1000 redemptions
///   - Auto-applied â†’ 20% off yearly for all new signups (no code needed)
///
/// Existing subscribers are unaffected. Promotions apply at subscription creation time.
/// </summary>
public class EditionPromotion : AuditableEntity<Guid>
{
    // â”€â”€ Identity â”€â”€

    /// <summary>The edition this promotion applies to.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Internal name for this promotion (e.g., "Launch Offer", "Black Friday 2026").</summary>
    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description visible to admins.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    // â”€â”€ Discount Configuration â”€â”€

    /// <summary>Type of discount: Percentage or FixedAmount.</summary>
    public PromotionType Type { get; set; }

    /// <summary>
    /// Discount value: 50 = "50% off" (Percentage) or 10.00 = "$10 off" (FixedAmount).
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountValue { get; set; }

    /// <summary>Required when Type=FixedAmount. The currency of the fixed discount.</summary>
    public Currency? DiscountCurrency { get; set; }

    // â”€â”€ Duration (Stripe-representable subset â€” R12) â”€â”€

    /// <summary>
    /// How long the discount lasts.
    /// Once = applies to one invoice; Forever = applies until cancelled; Months = repeating(DurationMonths).
    /// DurationDays (legacy) is deprecated â€” kept for migration, no longer read.
    /// </summary>
    public PromotionDurationType DurationType { get; set; } = PromotionDurationType.Once;

    /// <summary>
    /// Number of months the discount repeats. Required when DurationType=Months.
    /// Maps to Stripe coupon duration_in_months.
    /// </summary>
    public int? DurationMonths { get; set; }

    /// <summary>
    /// DEPRECATED â€” use DurationType instead. Kept in DB for migration; no longer read.
    /// How many days the discount lasts after applying (0 = forever).
    /// </summary>
    public int DurationDays { get; set; }

    /// <summary>
    /// Optional: restrict to a specific billing cycle. Null = all cycles.
    /// NOTE: ApplicableCycle is NOT representable in Stripe v1 â€” creation/flip validation
    /// rejects syncing promotions with this field set for self-service editions (R12).
    /// </summary>
    public BillingCycle? ApplicableCycle { get; set; }

    // â”€â”€ Promo Code (Stripe Promotion Codes) â”€â”€

    /// <summary>
    /// Customer-facing promo code. Null = no code (auto-applied promotion).
    /// E.g., "LAUNCH50", "BF2026".
    /// </summary>
    [MaxLength(50)]
    public string? PromoCode { get; set; }

    /// <summary>If true, customer must enter the code to receive the discount.</summary>
    public bool RequiresCode { get; set; }

    // â”€â”€ Validity Constraints â”€â”€

    /// <summary>Promotion is valid starting from this date. Null = immediately.</summary>
    public DateTime? ValidFrom { get; set; }

    /// <summary>Promotion expires after this date. Null = never expires.</summary>
    public DateTime? ValidUntil { get; set; }

    /// <summary>Maximum number of times this promotion can be redeemed. Null = unlimited.</summary>
    public int? MaxRedemptions { get; set; }

    /// <summary>Current number of times this promotion has been redeemed (synced from Stripe nightly).</summary>
    public int CurrentRedemptions { get; set; }

    /// <summary>
    /// If true, only first-time subscribers can use this promotion.
    /// NOT enforced via Stripe's first_time_transaction (meaningless â€” new Customer per signup).
    /// Enforced locally at webhook time via PromotionRedemption table (R12).
    /// </summary>
    public bool FirstTimeOnly { get; set; }

    /// <summary>Whether this promotion is currently active.</summary>
    public new bool IsActive { get; set; } = true;

    // â”€â”€ Stripe Sync Status â”€â”€

    /// <summary>
    /// Stripe Coupon ID created for this promotion (e.g. "BF2026_coupon").
    /// Null until synced or when promotion is NotSyncable.
    /// </summary>
    [MaxLength(255)]
    public string? StripeCouponId { get; set; }

    /// <summary>
    /// Stripe Promotion Code ID (e.g. "promo_Xxx"). Only set when PromoCode is non-null.
    /// </summary>
    [MaxLength(255)]
    public string? StripePromotionCodeId { get; set; }

    /// <summary>
    /// Current sync state with Stripe. Admin UI shows a badge based on this.
    /// NotSyncable = Free/Ultimate/contact-sales editions never sync; cycle-restricted promos.
    /// </summary>
    public PromoSyncStatus SyncStatus { get; set; } = PromoSyncStatus.NotSyncable;

    /// <summary>
    /// Human-readable reason why sync failed or why this promo is not syncable.
    /// Shown in the admin promo form SyncStatus badge.
    /// </summary>
    [MaxLength(500)]
    public string? SyncError { get; set; }

    /// <summary>UTC timestamp of the last successful Stripe sync.</summary>
    public DateTime? LastSyncedAt { get; set; }

    // â”€â”€ Navigation â”€â”€
    public Edition Edition { get; set; } = null!;
    public ICollection<PromotionRedemption> Redemptions { get; set; } = new List<PromotionRedemption>();
}

/// <summary>Type of promotional discount.</summary>
/// <summary>
/// Represents the PromotionType type.
/// </summary>
public enum PromotionType
{
    /// <summary>Percentage off (e.g., 50% off).</summary>
    Percentage = 1,

    /// <summary>Fixed amount off (e.g., $10 off).</summary>
    FixedAmount = 2,
}

/// <summary>
/// How long the Stripe coupon discount applies (Stripe-representable subset â€” R12).
/// Maps directly to Stripe coupon duration field.
/// </summary>
public enum PromotionDurationType
{
    /// <summary>Discount applies to a single invoice only.</summary>
    Once = 1,

    /// <summary>Discount applies to all invoices until subscription is cancelled.</summary>
    Forever = 2,

    /// <summary>
    /// Discount repeats for a fixed number of months (DurationMonths must be set).
    /// Maps to Stripe coupon duration=repeating, duration_in_months=DurationMonths.
    /// </summary>
    Months = 3,
}

/// <summary>
/// Stripe sync state for a promotion.
/// Shown as a badge in the admin promotion form (U16).
/// </summary>
public enum PromoSyncStatus
{
    /// <summary>
    /// This promotion cannot be synced to Stripe.
    /// Reasons: edition is Free/Ultimate/contact-sales-only; ApplicableCycle is set;
    /// FixedAmount without resolvable currency options.
    /// </summary>
    NotSyncable = 0,

    /// <summary>Sync is queued but has not yet run.</summary>
    Pending = 1,

    /// <summary>Successfully synced to Stripe. Stripe Checkout will show this promo code.</summary>
    Synced = 2,

    /// <summary>
    /// Last sync attempt failed. SyncError contains the reason.
    /// Nightly reconcile will retry.
    /// </summary>
    Failed = 3,
}
