using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A plan that tenants create and offer to their end-users.
/// Tenants can only include features from modules their Edition grants access to.
///
/// Each plan has a payment mode:
/// - Free: Instant assignment, no payment
/// - AdminOnly: Tenant admin assigns manually
/// - Online: End-user pays via Stripe Connect
/// </summary>
public class TenantPlan : AuditableEntity<Guid>
{
    /// <summary>Tenant that owns this plan.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Plan name (e.g., "Gold", "Silver", "Free").</summary>
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Plan description.</summary>
    [MaxLength(2000)]
    public string? Description { get; set; }

    /// <summary>Plan price (0 for free plans).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    /// <summary>Pricing currency.</summary>
    public Currency Currency { get; set; } = Currency.USD;

    /// <summary>Billing cycle for this plan.</summary>
    public BillingCycle BillingCycle { get; set; }

    /// <summary>Whether this plan is available for subscription.</summary>
    public new bool IsActive { get; set; } = true;

    /// <summary>Whether this is the default plan for new users (one per tenant).</summary>
    public bool IsDefault { get; set; }

    /// <summary>Display sort order.</summary>
    public int SortOrder { get; set; }

    // ── Payment Mode ──

    /// <summary>How users pay for this plan.</summary>
    public PlanPaymentMode PaymentMode { get; set; } = PlanPaymentMode.Free;

    // ── Stripe Sync (when PaymentMode = Online) ──

    /// <summary>Stripe Product ID for this plan.</summary>
    [MaxLength(100)]
    public string? StripeProductId { get; set; }

    /// <summary>Stripe Price ID for this plan.</summary>
    [MaxLength(100)]
    public string? StripePriceId { get; set; }

    // ── Trial ──

    /// <summary>Trial period in days (null = no trial).</summary>
    public int? TrialDays { get; set; }

    // ── Navigation ──

    public virtual ICollection<TenantPlanFeature> Features { get; set; }
        = new List<TenantPlanFeature>();

    public virtual ICollection<UserSubscription> Subscriptions { get; set; }
        = new List<UserSubscription>();
}

/// <summary>How users are charged for a plan.</summary>
public enum PlanPaymentMode
{
    /// <summary>No payment. Instant assignment.</summary>
    Free = 0,

    /// <summary>Admin assigns manually. Payment handled offline.</summary>
    AdminOnly = 1,

    /// <summary>End-user pays online via Stripe Connect.</summary>
    Online = 2,
}
