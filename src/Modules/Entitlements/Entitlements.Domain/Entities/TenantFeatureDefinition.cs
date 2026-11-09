using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A tenant-scoped feature definition — the Feature Catalog (Tier 2).
/// Mirrors the platform-level <see cref="Feature"/> entity used by Editions (Tier 1).
///
/// Tenants define reusable feature definitions (e.g. "max_projects", "api_access")
/// in a central catalog. These definitions are then assigned to plans via
/// <see cref="TenantPlanFeature"/> pivot records with plan-specific values.
///
/// This prevents key sprawl, enforces consistent ValueTypes across plans,
/// and enables a feature comparison matrix on the pricing page.
/// </summary>
public class TenantFeatureDefinition : AuditableEntity<Guid>
{
    /// <summary>The tenant that owns this feature definition.</summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// Stable feature identifier (e.g. "max_projects", "api_access").
    /// Unique per tenant — enforced by composite index (TenantId, Key).
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Key { get; set; } = string.Empty;

    /// <summary>English display name for admin UI and pricing pages.</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>Arabic display name for RTL admin UI and pricing pages.</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

    /// <summary>How the Value should be interpreted (Boolean, Numeric, String).</summary>
    public FeatureValueType ValueType { get; set; } = FeatureValueType.Boolean;

    /// <summary>
    /// Default value used as fallback if a plan does not override it.
    /// E.g. "false" for Boolean, "0" for Numeric, "" for String.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string DefaultValue { get; set; } = string.Empty;

    /// <summary>
    /// UI grouping category (e.g. "Limits", "Access", "Modules").
    /// Used to organize features in the plan builder and comparison matrix.
    /// </summary>
    [MaxLength(100)]
    public string? Category { get; set; }

    /// <summary>Help text / tooltip shown in the plan builder UI.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>Display order within its category.</summary>
    public int SortOrder { get; set; }

    /// <summary>Whether this definition is active and available for assignment to plans.</summary>
    public new bool IsActive { get; set; } = true;

    // ── Navigation ──

    /// <summary>All plan-feature pivot records referencing this definition.</summary>
    public virtual ICollection<TenantPlanFeature> PlanFeatures { get; set; } =
        new List<TenantPlanFeature>();
}
