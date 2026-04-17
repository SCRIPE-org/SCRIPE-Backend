using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A single feature key/value definition within a TenantPlan (Tier 2).
/// Allows tenants to specify per-plan limits and toggles for their own
/// feature set (e.g. max_projects=10, api_access=true, export_formats=csv,pdf).
/// </summary>
public class TenantPlanFeature : Entity<Guid>
{
    /// <summary>The plan this feature definition belongs to.</summary>
    public Guid TenantPlanId { get; set; }

    /// <summary>
    /// Stable feature identifier defined by the tenant (e.g. "max_projects", "api_access").
    /// Not validated against the platform Feature table — fully tenant-defined.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// The value for this feature on this plan.
    /// Interpretation depends on ValueType:
    ///   Boolean → "true"/"false"
    ///   Numeric  → integer string; -1 = unlimited
    ///   String   → freeform (e.g. "csv,pdf,xlsx")
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Value { get; set; } = string.Empty;

    /// <summary>How the Value should be interpreted by the application.</summary>
    public FeatureValueType ValueType { get; set; } = FeatureValueType.Boolean;

    /// <summary>Optional display label shown in the plan builder UI.</summary>
    [MaxLength(300)]
    public string? DisplayName { get; set; }

    // ── Navigation ──
    public TenantPlan TenantPlan { get; set; } = null!;
}
