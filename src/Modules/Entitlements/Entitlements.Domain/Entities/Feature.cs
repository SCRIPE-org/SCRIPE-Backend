using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Defines a controllable platform feature (boolean toggle, numeric quota, or string config).
/// Name is the stable SYSTEM KEY (e.g. "Identity.MaxAdminsPerTenant").
/// DisplayNameEn/Ar are user-facing labels for the UI.
/// </summary>
public class Feature : AuditableEntity<Guid>
{
    /// <summary>Stable system key, e.g. "Identity.MaxAdminsPerTenant". Never changes.</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>User-facing label in English, e.g. "Max Admins Per Tenant".</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>User-facing label in Arabic, e.g. "الحد الأقصى للمشرفين لكل مستأجر".</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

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

    /// <summary>Human-readable description (English).</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>UI grouping, e.g. "Modules", "Quotas", "Security", "Configuration".</summary>
    [MaxLength(100)]
    public string? Category { get; set; }

    /// <summary>Sort order within category for UI display.</summary>
    public int SortOrder { get; set; }

    /// <summary>If false, hidden from edition management UI (internal-only feature).</summary>
    public bool IsVisibleInUI { get; set; } = true;

    /// <summary>If true, managed by FeatureSeeder and not user-editable via API.</summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// If true, this feature is for marketing/display purposes only (e.g. "24/7 Support", "Dedicated Account Manager").
    /// Marketing features appear on plan cards and comparison tables but are NEVER enforced by FeatureCheckBehavior.
    /// They are stored in EditionFeature like system features but skipped during runtime gating.
    /// </summary>
    public bool IsMarketingOnly { get; set; }

    // ── Navigation ──
    public virtual ICollection<EditionFeature> EditionFeatures { get; set; } =
        new List<EditionFeature>();
}
