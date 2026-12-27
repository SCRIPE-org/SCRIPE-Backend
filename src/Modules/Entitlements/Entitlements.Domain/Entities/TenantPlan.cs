// FENCE: Future Catalog.CustomerPlan — do NOT add new features. Migrate when Catalog (Phase 7) is ready.
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A plan that a Tenant creates for their own end-users (Tier 2).
/// Elevated to full parity with <see cref="Edition"/> (Tier 1):
///   - Feature catalog via TenantFeatureDefinition pivot
///   - Multi-currency pricing via TenantPlanPrice
///   - Immutable versioning via TenantPlanVersion
///   - Promotional codes via TenantPlanPromotion
///   - Lifecycle states via PlanStatus (Draft â†’ Published â†’ Archived)
/// </summary>
/// <remarks>
/// Boundary note: this Entitlements entity supports tenant plan/subscription
/// monetization, but it is not the general tenant Finance Lite model. Future
/// customer invoices, receipts, refunds, balances, and taxes should live in a
/// dedicated Finance module.
/// </remarks>
/// <summary>
/// Represents the TenantPlan type.
/// </summary>
public class TenantPlan : AuditableEntity<Guid>
{
    // â”€â”€ Identity â”€â”€

    /// <summary>The tenant that owns and manages this plan.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Internal name (unique per tenant).</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>English display name shown on pricing pages.</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>Arabic display name shown on pricing pages.</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

    /// <summary>Marketing description for the plan (pricing page copy).</summary>
    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>Short tagline (e.g. "Best for growing teams").</summary>
    [MaxLength(200)]
    public string? Tagline { get; set; }

    // â”€â”€ Lifecycle â”€â”€

    /// <summary>Plan lifecycle status: Draft, Published, or Archived.</summary>
    public PlanStatus Status { get; set; } = PlanStatus.Draft;

    /// <summary>Whether this plan is visible on the tenant's public pricing page.</summary>
    public bool IsPublic { get; set; } = true;

    /// <summary>Whether this plan is retired (no new signups allowed).</summary>
    public bool IsRetired { get; set; }

    /// <summary>Whether this plan is currently active.</summary>
    public new bool IsActive { get; set; } = true;

    // â”€â”€ Visual / Marketing â”€â”€

    /// <summary>Sort order for display on pricing pages (ascending).</summary>
    public int SortOrder { get; set; }

    /// <summary>Badge text for pricing page highlight (e.g. "Most Popular", "Best Value").</summary>
    [MaxLength(50)]
    public string? BadgeText { get; set; }

    /// <summary>Hex color for plan card (e.g. "#6366f1").</summary>
    [MaxLength(20)]
    public string? Color { get; set; }

    /// <summary>Icon identifier for the plan card.</summary>
    [MaxLength(50)]
    public string? IconName { get; set; }

    // â”€â”€ Capacity â”€â”€

    /// <summary>
    /// Maximum concurrent active subscribers per plan. Null = unlimited.
    /// Used to limit how many users can be on this plan.
    /// </summary>
    public int? MaxSubscribers { get; set; }

    /// <summary>
    /// Maximum users within a single subscription. -1 = unlimited.
    /// Preserved from original entity for backwards compatibility.
    /// </summary>
    public int MaxUsers { get; set; } = -1;

    // â”€â”€ Billing Controls â”€â”€

    /// <summary>Whether this plan supports monthly billing.</summary>
    public bool AllowMonthly { get; set; } = true;

    /// <summary>Whether this plan supports yearly billing.</summary>
    public bool AllowYearly { get; set; } = true;

    /// <summary>Whether this plan supports lifetime (one-time) billing.</summary>
    public bool AllowLifetime { get; set; }

    /// <summary>Whether this plan allows trial periods.</summary>
    public bool AllowTrial { get; set; } = true;

    /// <summary>Whether end-users can self-subscribe to this plan.</summary>
    public bool IsSelfServiceEnabled { get; set; } = true;

    /// <summary>Whether this plan requires contacting sales (enterprise plan).</summary>
    public bool IsContactSalesOnly { get; set; }

    // â”€â”€ Trial Configuration â”€â”€

    /// <summary>Number of trial days before billing starts. 0 = no trial.</summary>
    public int TrialDays { get; set; }

    /// <summary>Whether the trial period is free (true) or discounted (false).</summary>
    public bool TrialIsFree { get; set; } = true;

    /// <summary>Discount percentage during trial (0-100). Only used when TrialIsFree = false.</summary>
    public int TrialDiscountPercent { get; set; } = 100;

    // â”€â”€ Lifecycle Controls â”€â”€

    /// <summary>Number of grace period days after expiry before suspension.</summary>
    public int GracePeriodDays { get; set; }

    /// <summary>
    /// Fallback plan when this plan is archived or subscription expires.
    /// Null = no fallback (subscription simply expires).
    /// </summary>
    public Guid? FallbackPlanId { get; set; }

    /// <summary>Plan tier level for hierarchy ordering (0 = Free, 1 = Basic, 2 = Pro, etc.).</summary>
    public int TierLevel { get; set; }

    /// <summary>Current published version number. Incremented on each publish.</summary>
    public int CurrentVersion { get; set; } = 1;

    // â”€â”€ Navigation â”€â”€

    /// <summary>Feature assignments (pivot to TenantFeatureDefinition catalog).</summary>
    public virtual ICollection<TenantPlanFeature> Features { get; set; } =
        new List<TenantPlanFeature>();

    /// <summary>Multi-currency Ã— multi-cycle pricing matrix.</summary>
    public virtual ICollection<TenantPlanPrice> Prices { get; set; } = new List<TenantPlanPrice>();

    /// <summary>Immutable version snapshots for grandfathering.</summary>
    public ICollection<TenantPlanVersion> Versions { get; set; } = new List<TenantPlanVersion>();

    /// <summary>Promotional codes and discounts for this plan.</summary>
    public virtual ICollection<TenantPlanPromotion> Promotions { get; set; } =
        new List<TenantPlanPromotion>();

    /// <summary>All customer account subscriptions to this plan.</summary>
    public virtual ICollection<CustomerAccountSubscription> Subscriptions { get; set; } =
        new List<CustomerAccountSubscription>();

    /// <summary>Self-referencing fallback plan.</summary>
    public virtual TenantPlan? FallbackPlan { get; set; }
}
