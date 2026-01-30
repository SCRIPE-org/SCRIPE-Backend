using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// MenuItem entity for dynamic navigation menus.
/// Supports hierarchical structure and permission-based filtering.
/// </summary>
public class MenuItem : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Slug { get; set; } = null!;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    [MaxLength(500)]
    public string? Href { get; set; }

    [MaxLength(100)]
    public string? Icon { get; set; }

    public int Order { get; set; }

    public Guid? ParentMenuItemId { get; set; }

    /// <summary>
    /// Resource name for permission lookup (e.g., "products", "users").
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
}
