using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Links a tenant to an edition (plan). Phase 1 uses Base + Active only.
/// Phase 2 extends to Trial, AddOn, and full lifecycle statuses.
/// </summary>
public class TenantSubscription : AuditableEntity<Guid>
{
    /// <summary>The tenant that owns this subscription.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The edition (plan) this subscription is for.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Base (primary), Trial, or AddOn.</summary>
    public SubscriptionType Type { get; set; }

    /// <summary>Current status of this subscription.</summary>
    public SubscriptionStatus Status { get; set; }

    /// <summary>When this subscription started.</summary>
    public DateTime StartDate { get; set; }

    /// <summary>When this subscription ends (null = indefinite).</summary>
    public DateTime? EndDate { get; set; }

    /// <summary>Phase 2: When the trial period expires.</summary>
    public DateTime? TrialEndsAt { get; set; }

    /// <summary>Phase 2: Grace period end after trial/payment failure.</summary>
    public DateTime? GracePeriodEndsAt { get; set; }

    /// <summary>What happens when this subscription expires. Default = use fallback if available.</summary>
    public ExpiryBehavior ExpiryBehavior { get; set; } = ExpiryBehavior.Fallback;

    // ── Downgrade Tracking ──

    /// <summary>If this is a fallback/downgrade sub, the original edition ID.</summary>
    public Guid? DowngradedFromEditionId { get; set; }

    /// <summary>Original subscription type before downgrade (Monthly, Yearly, etc.).</summary>
    public SubscriptionType? DowngradedFromType { get; set; }

    /// <summary>Original subscription end date before downgrade.</summary>
    public DateTime? DowngradedFromEndDate { get; set; }

    /// <summary>When the downgrade occurred.</summary>
    public DateTime? DowngradedAt { get; set; }

    // ── Suspension ──

    /// <summary>Human-readable reason for suspension (e.g. "Late payment", "TOS violation").</summary>
    [MaxLength(500)]
    public string? SuspensionReason { get; set; }

    // ── Navigation ──
    public Edition Edition { get; set; } = null!;
    public Edition? DowngradedFromEdition { get; set; }
    public TrialSnapshot? TrialSnapshot { get; set; }
}
