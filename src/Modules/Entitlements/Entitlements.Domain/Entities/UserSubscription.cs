using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A User's subscription to a Tenant-defined plan (Tier 2).
///
/// Module boundary rule: UserId is a plain Guid (no navigation property to Identity.User).
/// The Entitlements module NEVER references Identity entities directly —
/// cross-module data flows through Core interfaces only.
/// Same pattern as how TenantSubscription holds Guid TenantId without a FK nav prop.
/// </summary>
/// <remarks>
/// <strong>Intentional Immutability:</strong> UserSubscriptions are immutable after creation.
/// Admins Cancel the existing record and Create a new one (Cancel + Replace flow).
/// This preserves a clean audit trail, avoids mid-cycle plan/pricing confusion,
/// and aligns with Stripe Connect billing semantics planned for Phase 10.
/// The frontend therefore shows only View / Cancel / Renew actions — no Edit form.
/// </remarks>
public class UserSubscription : AuditableEntity<Guid>
{
    /// <summary>
    /// ID of the end-user (Identity.User.Id).
    /// Plain Guid — no EF navigation property to preserve module boundary.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// The tenant whose plan the user subscribed to.
    /// Used for tenant-scoped queries and data isolation.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>The plan the user is subscribed to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>Current lifecycle status of this subscription.</summary>
    public UserSubscriptionStatus Status { get; set; } = UserSubscriptionStatus.Active;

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
    /// Populated when Stripe Connect is enabled (Phase 10).
    /// Reserved for future use — null until then.
    /// </summary>
    [MaxLength(255)]
    public string? ExternalRef { get; set; }

    /// <summary>Admin notes about this subscription (internal only).</summary>
    [MaxLength(1000)]
    public string? Notes { get; set; }

    // ── Navigation ──
    /// <summary>The tenant plan this subscription is for.</summary>
    public TenantPlan TenantPlan { get; set; } = null!;

    // ── Computed helpers (not persisted) ── 

    /// <summary>True if subscription status is Active, Trial, or Free.</summary>
    public bool IsActive =>
        Status == UserSubscriptionStatus.Active ||
        Status == UserSubscriptionStatus.Trial ||
        Status == UserSubscriptionStatus.Free;

    /// <summary>True if subscription expires within the next 7 days.</summary>
    public bool IsExpiringSoon =>
        ExpiresAt.HasValue && ExpiresAt.Value <= DateTime.UtcNow.AddDays(7);

    /// <summary>Days remaining until expiry. Null for non-expiring (Lifetime) plans.</summary>
    public int? DaysRemaining =>
        ExpiresAt.HasValue
            ? Math.Max(0, (int)(ExpiresAt.Value - DateTime.UtcNow).TotalDays)
            : null;
}
