using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A customer account's subscription to a Tenant-defined plan (Tier 2).
///
/// Module boundary rule: CustomerAccountId is a plain Guid (no navigation property to Identity.CustomerAccount).
/// The Entitlements module NEVER references Identity entities directly —
/// cross-module data flows through Core interfaces only.
/// Same pattern as how TenantSubscription holds Guid TenantId without a FK nav prop.
/// </summary>
/// <remarks>
/// <strong>Intentional Immutability:</strong> CustomerAccountSubscriptions are immutable after creation.
/// Users Cancel the existing record and Create a new one (Cancel + Replace flow).
/// This preserves a clean audit trail, avoids mid-cycle plan/pricing confusion,
/// and aligns with external payment processor billing semantics.
/// The frontend therefore shows only View / Cancel / Renew actions — no Edit form.
/// </remarks>
/// <remarks>
/// Boundary note: this Entitlements entity supports tenant plan/subscription
/// monetization, but it is not the general tenant Finance Lite model. Future
/// customer invoices, receipts, refunds, balances, and taxes should live in a
/// dedicated Finance module.
/// </remarks>
/// <summary>
/// Represents the CustomerAccountSubscription type.
/// </summary>
public class CustomerAccountSubscription : AuditableEntity<Guid>
{
    /// <summary>
    /// Identity.CustomerAccount.Id identifies the billing subject.
    /// The operational user is never the subscription owner.
    /// Plain Guid — no EF navigation property to preserve module boundary.
    /// </summary>
    public Guid CustomerAccountId { get; set; }

    /// <summary>
    /// The tenant whose plan the customer account subscribed to.
    /// Used for tenant-scoped queries and data isolation.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>The plan the customer account is subscribed to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>Current lifecycle status of this subscription.</summary>
    public CustomerAccountSubscriptionStatus Status { get; set; } = CustomerAccountSubscriptionStatus.Active;

    /// <summary>When the subscription became active (after trial if applicable).</summary>
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the subscription expires.
    /// Null for Lifetime plans (never expires after activation).
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>When the user explicitly cancelled the subscription. Null if not cancelled.</summary>
    public DateTime? CancelledAt { get; set; }

    /// <summary>When the trial period ends. Null if no trial.</summary>
    public DateTime? TrialEndsAt { get; set; }

    /// <summary>Whether to automatically renew this subscription on expiry.</summary>
    public bool IsAutoRenew { get; set; } = true;

    /// <summary>
    /// External payment reference (e.g. Stripe subscription ID).
    /// Populated when payment integration is configured.
    /// Reserved for external billing providers — null until then.
    /// </summary>
    [MaxLength(255)]
    public string? ExternalRef { get; set; }

    /// <summary>User notes about this subscription (internal only).</summary>
    [MaxLength(1000)]
    public new string? Notes { get; set; }

    // â”€â”€ Version Pinning (Grandfathering) â”€â”€

    /// <summary>
    /// The plan version number this subscription is pinned to.
    /// Null = always uses the latest version.
    /// Set when plan is republished — existing subscribers keep their version.
    /// </summary>
    public int? TenantPlanVersionNumber { get; set; }

    // â”€â”€ Promotion Tracking â”€â”€

    /// <summary>The promotion applied at subscription time. Null = no promo used.</summary>
    public Guid? PromotionId { get; set; }

    /// <summary>Snapshot of the promo code used (for audit — survives promotion deletion).</summary>
    [MaxLength(50)]
    public string? PromotionCode { get; set; }

    /// <summary>The discount amount applied from the promotion.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; }

    /// <summary>The original pre-discount price.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? OriginalPrice { get; set; }

    // â”€â”€ Payment â”€â”€

    /// <summary>Payment method identifier (e.g. "stripe", "manual", "free").</summary>
    [MaxLength(50)]
    public string? PaymentMethod { get; set; }

    /// <summary>External payment ID (Stripe payment intent/session ID).</summary>
    [MaxLength(255)]
    public string? ExternalPaymentId { get; set; }

    // â”€â”€ Grace Period â”€â”€

    /// <summary>When the grace period ends after expiry. Null if not in grace period.</summary>
    public DateTime? GracePeriodEndsAt { get; set; }

    /// <summary>When the subscription was suspended. Null if not suspended.</summary>
    public DateTime? SuspendedAt { get; set; }

    // â”€â”€ Self-Service â”€â”€

    /// <summary>Whether this subscription was created via self-service (true) or user assignment (false).</summary>
    public bool IsSelfService { get; set; }

    // â”€â”€ Navigation â”€â”€
    /// <summary>The tenant plan this subscription is for.</summary>
    public virtual TenantPlan TenantPlan { get; set; } = null!;

    /// <summary>The promotion used (nullable — may be deleted).</summary>
    public virtual TenantPlanPromotion? Promotion { get; set; }

    // â”€â”€ Computed helpers (not persisted) â”€â”€

    /// <summary>True if subscription status is Active, Trial, or Free.</summary>
    public new bool IsActive =>
        Status == CustomerAccountSubscriptionStatus.Active
        || Status == CustomerAccountSubscriptionStatus.Trial
        || Status == CustomerAccountSubscriptionStatus.Free;

    /// <summary>True if subscription expires within the next 7 days.</summary>
    public bool IsExpiringSoon =>
        ExpiresAt.HasValue && ExpiresAt.Value <= DateTime.UtcNow.AddDays(7);

    /// <summary>Days remaining until expiry. Null for non-expiring (Lifetime) plans.</summary>
    public int? DaysRemaining =>
        ExpiresAt.HasValue ? Math.Max(0, (int)(ExpiresAt.Value - DateTime.UtcNow).TotalDays) : null;
}
