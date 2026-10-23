using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Represents a versioned snapshot of an edition's feature values.
/// Created when an admin publishes a new version of an edition, enabling
/// staged rollouts, scheduled deployments, and at-renewal updates.
/// </summary>
public class EditionVersion : AuditableEntity<Guid>
{
    /// <summary>The edition this version belongs to.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Auto-incremented version number (1, 2, 3, ...).</summary>
    public int VersionNumber { get; set; }

    /// <summary>Admin-provided notes about what changed in this version.</summary>
    [MaxLength(2000)]
    [Core.Domain.Abstractions.AuditRedacted]
    public string? ChangeNotes { get; set; }

    /// <summary>How this version should be deployed to tenants.</summary>
    public RolloutStrategy RolloutStrategy { get; set; }

    /// <summary>Current deployment status.</summary>
    public RolloutStatus Status { get; set; }

    /// <summary>When to deploy (for Scheduled strategy). Null for other strategies.</summary>
    public DateTime? ScheduledAt { get; set; }

    /// <summary>Percentage of tenants to deploy to first (for Staged strategy, e.g. 10).</summary>
    public int? CanaryPercentage { get; set; }

    /// <summary>
    /// JSON snapshot of feature values at publish time.
    /// Format: { "featureId": "value", ... } (using encrypted IDs for portability).
    /// </summary>
    public string FeatureValuesJson { get; set; } = "{}";

    /// <summary>
    /// JSON snapshot of pricing at publish time. Null = no pricing change (keep current).
    /// Format: [{ "currency": "USD", "billingCycle": "Monthly", "amount": 29.99 }, ...]
    /// Follows Stripe's immutable Price pattern — existing subs keep old pricing (grandfathered).
    /// </summary>
    public string? PricingSnapshotJson { get; set; }

    /// <summary>When the rollout was completed (all tenants updated).</summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>When the rollout was canceled (if applicable).</summary>
    public DateTime? CanceledAt { get; set; }

    /// <summary>Who published this version (admin ID).</summary>
    public Guid? PublishedBy { get; set; }

    // ── Navigation ──
    public virtual Edition Edition { get; set; } = null!;
}
