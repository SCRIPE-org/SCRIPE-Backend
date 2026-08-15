// FENCE: Future Catalog.CustomerPlanPromotion — do NOT add new features. Migrate when Catalog (Phase 7) is ready.
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Promotional pricing for tenant plans — Tier 2 mirror of <see cref="EditionPromotion"/>.
/// 
/// Tenants can create promo codes for their own plans to drive user acquisition.
/// Supports percentage and fixed-amount discounts, with optional cycle restriction,
/// max redemptions, validity windows, and stackability.
///
/// Examples:
///   - "WELCOME20" → 20% off any plan for new users
///   - "YEARLY30"  → $30 off yearly plans only, max 500 redemptions
///   - Auto-applied → 10% off for all new subscribers (no code needed)
/// </summary>
public class TenantPlanPromotion : AuditableEntity<Guid>
{
    // ── Scoping ──

    /// <summary>The tenant that owns this promotion.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// The specific plan this promotion applies to.
    /// Null = applies to ALL plans for this tenant.
    /// </summary>
    public Guid? TenantPlanId { get; set; }

    // ── Identity ──

    /// <summary>
    /// Customer-facing promo code (e.g. "WELCOME20").
    /// Unique per tenant. Normalized to uppercase on save.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Internal description visible to tenant admins only.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    // ── Discount Configuration ──

    /// <summary>Type of discount: Percentage or FixedAmount.</summary>
    public PromotionType DiscountType { get; set; }

    /// <summary>
    /// Discount value: 50 = "50% off" (Percentage) or 10.00 = "$10 off" (FixedAmount).
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountValue { get; set; }

    // ── Constraints ──

    /// <summary>Maximum number of times this promotion can be redeemed. Null = unlimited.</summary>
    public int? MaxRedemptions { get; set; }

    /// <summary>Current number of times this promotion has been redeemed.</summary>
    public int CurrentRedemptions { get; set; }

    /// <summary>Promotion validity start date.</summary>
    public DateTime StartsAt { get; set; }

    /// <summary>Promotion expiry date. Null = never expires.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Whether this promotion is currently active.</summary>
    public new bool IsActive { get; set; } = true;

    /// <summary>Minimum plan price to qualify for this promotion. Null = no minimum.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? MinimumAmount { get; set; }

    /// <summary>
    /// Comma-separated billing cycles this promotion applies to.
    /// E.g. "Monthly,Yearly". Null = all cycles.
    /// </summary>
    [MaxLength(100)]
    public string? ApplicableCycles { get; set; }

    /// <summary>
    /// If true, discount is auto-applied without entering a code.
    /// If false, user must enter the Code to receive the discount.
    /// </summary>
    public bool IsAutoApplied { get; set; }

    /// <summary>
    /// If true, this promotion can be combined with other promotions.
    /// If false, only one non-stackable promotion can be applied at a time.
    /// </summary>
    public bool IsStackable { get; set; }

    // ── Navigation ──
    public virtual TenantPlan? TenantPlan { get; set; }
}
