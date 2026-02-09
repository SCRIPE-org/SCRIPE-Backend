using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// MenuItem entity for dynamic navigation menus.
/// Supports hierarchical structure, permission-based filtering,
/// bilingual names, and role-level visibility control.
/// </summary>
public class MenuItem : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Slug { get; set; } = null!;

    /// <summary>
    /// English display name.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameEn { get; set; } = null!;

    /// <summary>
    /// Arabic display name.
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string NameAr { get; set; } = null!;

    [MaxLength(500)]
    public string? Href { get; set; }

    [MaxLength(100)]
    public string? Icon { get; set; }

    public int Order { get; set; }

    public Guid? ParentMenuItemId { get; set; }

    /// <summary>
    /// Resource name for permission lookup (e.g., "admins", "roles").
    /// Used to resolve actions: {resource}.view, {resource}.create, etc.
    /// </summary>
    [MaxLength(100)]
    public string? Resource { get; set; }

    /// <summary>
    /// JSON array of tenant IDs or scope rules.
    /// null = visible to all tenants.
    /// ["id1", "id2"] = only these tenants.
    /// </summary>
    [MaxLength(2000)]
    public string? TenantScopeJson { get; set; }

    /// <summary>
    /// Optional feature flag dependency.
    /// </summary>
    [MaxLength(100)]
    public string? FeatureFlag { get; set; }

    // Navigation
    public virtual MenuItem? ParentMenuItem { get; set; }
    public virtual ICollection<MenuItem> Children { get; set; } = [];
    public virtual ICollection<RoleMenuItem> RoleMenuItems { get; set; } = [];
}
