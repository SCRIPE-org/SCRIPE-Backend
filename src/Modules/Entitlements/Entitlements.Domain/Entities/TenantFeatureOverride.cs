using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Per-tenant override for a specific feature value.
/// Takes highest priority in the resolution chain:
///   TenantFeatureOverride → EditionFeature → Feature.DefaultValue
/// Used for custom sales deals, e.g. "Sales deal #1234: give this tenant 500 admins".
/// </summary>
public class TenantFeatureOverride : AuditableEntity<Guid>
{
    /// <summary>The tenant this override applies to.</summary>
    public Guid TenantId { get; set; }

    /// <summary>The feature being overridden.</summary>
    public Guid FeatureId { get; set; }

    /// <summary>The override value (string-encoded, per Feature.ValueType).</summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = null!;

    /// <summary>Optional reason/justification for this override.</summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    // ── Navigation ──
    public virtual Feature Feature { get; set; } = null!;

    /// <summary>Optional cost impact for this override (1:1). May be null if override has no cost.</summary>
    public virtual OverrideCostAdjustment? CostAdjustment { get; set; }
}
