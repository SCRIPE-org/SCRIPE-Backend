using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Links a user to a tenant plan. Tracks the user's subscription lifecycle.
///
/// Sources:
/// - AdminAssigned: Tenant admin manually assigns the plan
/// - SelfService: User subscribes via Stripe Checkout
/// - AutoDefault: System auto-assigns the tenant's default plan
/// - ApiAssigned: Assigned programmatically via API
/// </summary>
public class UserSubscription : AuditableEntity<Guid>
{
    /// <summary>User who holds this subscription.</summary>
    public Guid UserId { get; set; }

    /// <summary>Tenant context (for data isolation).</summary>
    public Guid TenantId { get; set; }

    /// <summary>Plan the user is subscribed to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>Current subscription status.</summary>
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;

    /// <summary>When the subscription started.</summary>
    public DateTime StartDate { get; set; }

    /// <summary>When the subscription ends (null = indefinite/auto-renew).</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>When the trial period ends (null = no trial).</summary>
    public DateTime? TrialEndsAt { get; set; }

    // ── Pricing Snapshot ──

    /// <summary>Amount charged (locked at subscription time).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    /// <summary>Currency of the charge.</summary>
    public Currency Currency { get; set; }

    // ── Stripe Connect Sync ──

    /// <summary>Stripe Customer ID on the tenant's connected account.</summary>
    [MaxLength(100)]
    public string? StripeCustomerId { get; set; }

    /// <summary>Stripe Subscription ID on the tenant's connected account.</summary>
    [MaxLength(100)]
    public string? StripeSubscriptionId { get; set; }

    // ── Assignment Tracking ──

    /// <summary>How this subscription was created.</summary>
    public UserSubscriptionSource Source { get; set; }

    /// <summary>Admin who assigned this plan (null if self-service).</summary>
    public Guid? AssignedByAdminId { get; set; }

    /// <summary>Human-readable assignment source.</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(100)]
    public string AssignedBy { get; set; } = string.Empty;

    // ── Dunning (for paid plans) ──

    /// <summary>Number of dunning retry attempts.</summary>
    public int DunningAttempt { get; set; }

    // ── Billing Period ──

    /// <summary>Start of the current billing period.</summary>
    public DateTime? CurrentPeriodStart { get; set; }

    /// <summary>End of the current billing period.</summary>
    public DateTime? CurrentPeriodEnd { get; set; }

    // ── Navigation ──

    public virtual TenantPlan TenantPlan { get; set; } = null!;
}

/// <summary>How the user subscription was created.</summary>
public enum UserSubscriptionSource
{
    /// <summary>Tenant admin manually assigned the plan.</summary>
    AdminAssigned = 0,

    /// <summary>User subscribed via Stripe Checkout (self-service).</summary>
    SelfService = 1,

    /// <summary>System auto-assigned the default plan.</summary>
    AutoDefault = 2,

    /// <summary>Assigned programmatically via API.</summary>
    ApiAssigned = 3,
}
