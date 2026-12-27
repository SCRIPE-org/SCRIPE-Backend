// FENCE: Future Catalog.CustomerPlanVersion — do NOT add new features. Migrate when Catalog (Phase 7) is ready.
using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// An immutable snapshot of a tenant plan's features and pricing at a point in time.
/// Mirrors <see cref="EditionVersion"/> from Tier 1.
///
/// Used for grandfathering: when a plan is updated, existing subscribers
/// remain on their pinned version (via CustomerAccountSubscription.TenantPlanVersionNumber)
/// while new subscribers get the latest version.
///
/// The JSON snapshots capture the exact feature values and pricing at publish time.
/// </summary>
public class TenantPlanVersion : AuditableEntity<Guid>
{
    /// <summary>The plan this version belongs to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>Auto-incremented version number (1, 2, 3, ...).</summary>
    public int VersionNumber { get; set; }

    /// <summary>Optional notes describing what changed in this version.</summary>
    [MaxLength(2000)]
    [Core.Domain.Abstractions.AuditRedacted]
    public string? ChangeNotes { get; set; }

    /// <summary>
    /// JSON snapshot of feature assignments at publish time.
    /// Format: [{ "key": "...", "value": "...", "valueType": "..." }, ...]
    /// </summary>
    [Required]
    public string FeatureValuesJson { get; set; } = "[]";

    /// <summary>
    /// JSON snapshot of pricing at publish time. Null = pricing unchanged from previous version.
    /// Format: [{ "currency": "USD", "billingCycle": "Monthly", "amount": 9.99 }, ...]
    /// </summary>
    public string? PricingSnapshotJson { get; set; }

    /// <summary>Version lifecycle status.</summary>
    public PlanVersionStatus Status { get; set; } = PlanVersionStatus.Draft;

    /// <summary>When this version was published (null if still draft).</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>User who published this version.</summary>
    public Guid? PublishedBy { get; set; }

    /// <summary>When this version was archived (superseded by a newer version).</summary>
    public DateTime? ArchivedAt { get; set; }

    // â”€â”€ Navigation â”€â”€
    public TenantPlan TenantPlan { get; set; } = null!;
}

/// <summary>Lifecycle status of a plan version snapshot.</summary>
/// <summary>
/// Represents the PlanVersionStatus type.
/// </summary>
public enum PlanVersionStatus
{
    /// <summary>Version created but not yet published.</summary>
    Draft = 0,

    /// <summary>Active version — new subscribers get this version.</summary>
    Published = 1,

    /// <summary>Superseded by a newer version — only for grandfathered subscribers.</summary>
    Archived = 2,
}
