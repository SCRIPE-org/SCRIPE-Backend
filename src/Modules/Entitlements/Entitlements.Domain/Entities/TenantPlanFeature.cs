// FENCE: Future Catalog.CustomerPlanFeature — do NOT add new features. Migrate when Catalog (Phase 7) is ready.
using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Pivot table linking a <see cref="TenantPlan"/> to a <see cref="TenantFeatureDefinition"/>
/// with a plan-specific override value.
///
/// Refactored from inline key/value to catalog-backed pivot:
///   - Key, ValueType, DisplayName moved to TenantFeatureDefinition (catalog)
///   - This entity only stores the plan-specific Value override
///
/// Mirrors the EditionFeature pivot pattern from Tier 1.
/// </summary>
public class TenantPlanFeature : Entity<Guid>
{
    /// <summary>The plan this feature assignment belongs to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>The feature definition from the catalog.</summary>
    public Guid TenantFeatureDefinitionId { get; set; }

    /// <summary>
    /// The value for this feature on this plan (overrides the definition's DefaultValue).
    /// Interpretation depends on TenantFeatureDefinition.ValueType:
    ///   Boolean → "true"/"false"
    ///   Numeric → integer string; -1 = unlimited
    ///   String  → freeform (e.g. "csv,pdf,xlsx")
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = string.Empty;

    // ── Navigation ──
    public virtual TenantPlan TenantPlan { get; set; } = null!;
    public virtual TenantFeatureDefinition TenantFeatureDefinition { get; set; } = null!;
}
