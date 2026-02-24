using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Defines a controllable platform feature (boolean toggle, numeric quota, or string config).
/// Examples: "Chat.Enabled", "Identity.MaxAdminsPerTenant", "ERP.ExportFormat".
/// </summary>
public class Feature : AuditableEntity<Guid>
{
    /// <summary>Unique feature name, e.g. "Identity.MaxAdminsPerTenant".</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>How the Value string should be interpreted.</summary>
    public FeatureValueType ValueType { get; set; }

    /// <summary>Fallback value when no edition or override specifies this feature.</summary>
    [Required]
    [MaxLength(500)]
    public string DefaultValue { get; set; } = null!;

    /// <summary>Which module owns this feature, e.g. "Chat", "Identity", "ERP".</summary>
    [Required]
    [MaxLength(100)]
    public string Module { get; set; } = null!;

    /// <summary>Human-readable description.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>If true, managed by FeatureSeeder and not user-editable via API.</summary>
    public bool IsSystem { get; set; }

    // ── Navigation ──
    public ICollection<EditionFeature> EditionFeatures { get; set; } = new List<EditionFeature>();
}
