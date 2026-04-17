using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A plan that a Tenant creates for their own end-users (Tier 2).
/// Tenants define the plan name, pricing, billing cycle, trial period,
/// and a list of feature keys (TenantPlanFeature) that determine what
/// an active subscriber gets access to.
/// </summary>
public class TenantPlan : AuditableEntity<Guid>
{
    /// <summary>The tenant that owns and manages this plan.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Human-readable name shown to end-users (e.g. "Pro Plan").</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description of plan benefits.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>Price per billing cycle in the specified currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    /// <summary>
    /// ISO 4217 currency code (e.g. "USD", "EUR").
    /// Stored as string — Tier 2 tenants may use any currency independently.
    /// </summary>
    [Required]
    [MaxLength(10)]
    public string Currency { get; set; } = "USD";

    /// <summary>How often the plan is billed (Monthly, Yearly, Lifetime, Free).</summary>
    public PlanBillingCycle BillingCycle { get; set; } = PlanBillingCycle.Monthly;

    /// <summary>Whether this plan is currently active and accepting new subscribers.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether this plan is visible on the tenant's public pricing page.
    /// False = internal/unlisted plan (e.g. enterprise deals).
    /// </summary>
    public bool IsPublic { get; set; } = true;

    /// <summary>
    /// Number of trial days before billing starts.
    /// 0 = no trial period.
    /// </summary>
    public int TrialDays { get; set; }

    /// <summary>
    /// Maximum concurrent active subscribers allowed on this plan.
    /// -1 = unlimited.
    /// </summary>
    public int MaxUsers { get; set; } = -1;

    /// <summary>Sort order for display on pricing pages (ascending).</summary>
    public int SortOrder { get; set; }

    // ── Navigation ──
    /// <summary>Feature keys and their limits/values for subscribers on this plan.</summary>
    public ICollection<TenantPlanFeature> Features { get; set; } = new List<TenantPlanFeature>();

    /// <summary>All user subscriptions to this plan.</summary>
    public ICollection<UserSubscription> Subscriptions { get; set; } = new List<UserSubscription>();
}
