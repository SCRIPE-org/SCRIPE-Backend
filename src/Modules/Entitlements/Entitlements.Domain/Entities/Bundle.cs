using System.ComponentModel.DataAnnotations;

namespace Entitlements.Domain.Entities;

/// <summary>
/// A named package that maps to a set of permission grants/denies and feature toggles.
/// Name is the stable SYSTEM KEY (e.g. "Packages.AdminFull").
/// DisplayNameEn/Ar are user-facing labels for the UI.
/// </summary>
public class Bundle : AuditableEntity<Guid>
{
    /// <summary>Stable system key, e.g. "Packages.AdminFull". Never changes.</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>User-facing label in English, e.g. "Full Admin Access".</summary>
    [MaxLength(300)]
    public string? DisplayNameEn { get; set; }

    /// <summary>User-facing label in Arabic, e.g. "وصول المشرف الكامل".</summary>
    [MaxLength(300)]
    public string? DisplayNameAr { get; set; }

    /// <summary>Human-readable description of what this bundle grants.</summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>"system" = global bundle, "reseller" = scoped to <see cref="CreatedByTenantId"/>.</summary>
    [Required]
    [MaxLength(50)]
    public string Scope { get; set; } = "system";

    /// <summary>
    /// Null = system bundle (created by NEXORA admins).
    /// Non-null = reseller bundle, visible only to this tenant and its children.
    /// </summary>
    public Guid? CreatedByTenantId { get; set; }

    /// <summary>If true, managed by BundleSeeder and not user-editable via API.</summary>
    public bool IsSystem { get; set; }

    /// <summary>If true, no new editions can reference this bundle.</summary>
    public bool IsRetired { get; set; }

    // ── Navigation ──
    public ICollection<BundlePermissionRule> PermissionRules { get; set; } =
        new List<BundlePermissionRule>();

    public ICollection<BundleFeatureRule> FeatureRules { get; set; } =
        new List<BundleFeatureRule>();

    public ICollection<EditionBundle> EditionBundles { get; set; } = new List<EditionBundle>();
}
