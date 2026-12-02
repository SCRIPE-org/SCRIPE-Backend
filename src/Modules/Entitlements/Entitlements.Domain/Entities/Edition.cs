using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Entitlements.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A named plan that bundles feature values (e.g. "Basic", "Pro", "Enterprise Reseller").
/// System editions are created by SCRIPE admins. Retail editions are created by reseller tenants.
/// </summary>
public class Edition : AuditableEntity<Guid>
{
    /// <summary>Internal unique name, e.g. "basic", "pro", "enterprise-reseller".</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>Display name in English.</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>Display name in Arabic.</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

    /// <summary>Optional description of this edition.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Short marketing tagline for pricing cards (e.g. "Best for growing teams").</summary>
    [MaxLength(200)]
    public string? Tagline { get; set; }

    /// <summary>
    /// JSON array of recommendation badge labels shown on the pricing comparison page.
    /// E.g. ["Best Value", "Most Popular"]. Empty/null = no badges shown.
    /// Multiple badges are supported per edition.
    /// </summary>
    [MaxLength(1000)]
    public string? RecommendationLabels { get; set; }

    /// <summary>True if created by the platform (not a reseller).</summary>
    public bool IsSystem { get; set; }

    /// <summary>Classification distinguishing external commercial editions from internal company editions.</summary>
    public EditionScope Scope { get; set; } = EditionScope.Commercial;

    /// <summary>Computed property: true when this edition is scoped exclusively for internal company use.</summary>
    [NotMapped]
    public bool IsInternal => Scope == EditionScope.Internal;

    /// <summary>True if this edition is retired (no new assignments allowed).</summary>
    public bool IsRetired { get; set; }

    /// <summary>
    /// Foreign key to EditionCategory for grouping in the signup plan picker.
    /// Null = uncategorized (shown in the default group).
    /// </summary>
    public Guid? EditionCategoryId { get; set; }

    /// <summary>
    /// Navigation property to the EditionCategory lookup.
    /// </summary>
    public virtual EditionCategory? EditionCategory { get; set; }

    /// <summary>
    /// Hierarchical tier level for feature/theme gating.
    /// Higher levels automatically inherit all access from lower levels.
    /// Fully dynamic: admin sets any integer value (0, 1, 2, 3, … N).
    /// The Edition.Name / DisplayName IS the human-readable tier label.
    /// 0 = Free tier, 1+ = progressively higher premium tiers.
    /// </summary>
    public int TierLevel { get; set; }

    /// <summary>
    /// Null = system edition. Non-null = retail edition created by this tenant (reseller).
    /// </summary>
    public Guid? CreatedByTenantId { get; set; }

    /// <summary>
    /// Edition to auto-downgrade to when subscription expires (e.g. Pro → Free).
    /// Null = suspend tenant on expiry instead of downgrading.
    /// </summary>
    public Guid? FallbackEditionId { get; set; }

    /// <summary>
    /// What happens when a tenant downgrades to this edition and their resources
    /// exceed the new limits. Default = Block (reject the change).
    /// </summary>
    public OverflowPolicy OverflowPolicy { get; set; } = OverflowPolicy.Block;

    // ── Billing Type Controls ──
    // Per-edition toggles for allowed subscription types (like Stripe per-product Prices).

    /// <summary>Whether Monthly subscriptions are allowed for this edition.</summary>
    public bool AllowMonthly { get; set; } = true;

    /// <summary>Whether Yearly subscriptions are allowed for this edition.</summary>
    public bool AllowYearly { get; set; } = true;

    /// <summary>Whether Lifetime (one-time purchase) is allowed for this edition.</summary>
    public bool AllowLifetime { get; set; } = true;

    /// <summary>Whether Trial subscriptions are allowed for this edition.</summary>
    public bool AllowTrial { get; set; } = true;

    /// <summary>
    /// Computed property: true when this edition is a commercial free-tier plan.
    /// Free editions have NO billing types enabled (no Trial, Monthly, Yearly, or Lifetime)
    /// and are never internal company editions.
    /// They are provisioned as permanent ($0) subscriptions with no end date.
    /// This property centralizes the free-edition detection logic that was previously
    /// scattered across AssignEdition, ChangeEdition, and RenewSubscription handlers.
    /// </summary>
    public bool IsFree =>
        Scope != EditionScope.Internal
        && !AllowTrial
        && !AllowMonthly
        && !AllowYearly
        && !AllowLifetime
        && !IsContactSalesOnly;

    // ── Self-Service Controls ──
    // Controls how tenants can subscribe to this edition.

    /// <summary>
    /// Whether this edition is available for self-service checkout (Stripe Checkout).
    /// When true, tenants can subscribe via the checkout UI.
    /// When false, an admin must assign the edition manually or use Contact Sales.
    /// </summary>
    public bool IsSelfServiceEnabled { get; set; } = true;

    /// <summary>
    /// Whether this edition requires the "Contact Sales" flow exclusively.
    /// When true, self-service checkout is disabled and a payment link must be
    /// generated by an admin. Typically used for Enterprise / custom pricing.
    /// </summary>
    public bool IsContactSalesOnly { get; set; }

    // ── Trial Configuration ──
    // Like Stripe trial_period_days (up to 730) + Chargebee end-of-trial action.

    /// <summary>Trial duration in days (1–730). Default 14.</summary>
    [Range(1, 730)]
    public int TrialDurationDays { get; set; } = 14;

    /// <summary>
    /// If true, trial is completely free ($0).
    /// If false, trial uses discounted pricing (see TrialDiscountPercent).
    /// </summary>
    public bool TrialIsFree { get; set; } = true;

    /// <summary>
    /// Discount percentage for paid trials (0–100). Only used when TrialIsFree=false.
    /// E.g., 50 = "50% off during trial" (like Google's intro offers).
    /// </summary>
    [Range(0, 100)]
    public int TrialDiscountPercent { get; set; } = 100;

    // ── Grace Period ──
    // Like Chargebee/Recurly dunning grace period.

    /// <summary>
    /// Days of grace after subscription expires before suspension/downgrade.
    /// Default 0 = immediate action.
    /// </summary>
    [Range(0, 365)]
    public int GracePeriodDays { get; set; } = 0;

    /// <summary>
    /// Maximum number of active subscriptions allowed for this edition globally.
    /// -1 = unlimited (default). 0 = no new subscriptions allowed.
    /// Enforced in AssignEditionCommandHandler before creating a new subscription.
    /// </summary>
    public int MaxActiveSubscriptions { get; set; } = -1;

    // ── Stripe Connect ──

    /// <summary>
    /// Per-edition commission rate for Stripe Connect (0.00–1.00).
    /// Null = use global default from appsettings.
    /// Resolution chain: TenantOverride → EditionRate → GlobalDefault.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal? ConnectCommissionRate { get; set; }

    /// <summary>Current published version number. Starts at 1.</summary>
    public int CurrentVersion { get; set; } = 1;

    // ── Stripe Catalog Sync ──

    /// <summary>
    /// Stripe Product ID from the catalog sync (e.g. "prod_Xxx").
    /// Null until first successful sync via IStripeCatalogSyncService.
    /// Free and Ultimate editions are never synced and keep this null.
    /// Keyed on metadata.scripe_edition_key = Edition.Name for stable reseed behaviour.
    /// </summary>
    [MaxLength(255)]
    public string? StripeProductId { get; set; }

    // ── Navigation ──
    public virtual Edition? FallbackEdition { get; set; }
    public virtual ICollection<EditionFeature> Features { get; set; } = new List<EditionFeature>();
    public virtual ICollection<EditionPrice> Prices { get; set; } = new List<EditionPrice>();
    public virtual ICollection<TenantSubscription> Subscriptions { get; set; } =
        new List<TenantSubscription>();
    public virtual ICollection<EditionVersion> Versions { get; set; } = new List<EditionVersion>();
    public ICollection<EditionPromotion> Promotions { get; set; } = new List<EditionPromotion>();
}
