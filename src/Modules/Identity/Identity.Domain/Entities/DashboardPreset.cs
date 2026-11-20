using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// A saved dashboard theme preset (system-built-in or admin-created).
/// Contains a complete DashboardThemeJson snapshot that can be applied to a tenant.
/// System presets are seeded and available to all tenants.
/// Admin-created presets belong to a specific tenant.
/// </summary>
public class DashboardPreset : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>
    /// Display name (e.g., "Corporate Blue", "Dark Minimal").
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// URL-friendly unique identifier (e.g., "corporate-blue").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Slug { get; set; } = null!;

    /// <summary>
    /// Short description for gallery cards.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Category for filtering (e.g., "corporate", "creative", "minimal", "dark").
    /// </summary>
    [MaxLength(50)]
    public string? Category { get; set; }

    /// <summary>
    /// Complete dashboard theme configuration as JSON.
    /// Contains all settings: colors, component styles, layout, behavior toggles, etc.
    /// Applied as a full snapshot to DashboardThemeJson on the tenant.
    /// </summary>
    [MaxLength(50000)]
    public string? ThemeDataJson { get; set; }

    /// <summary>
    /// Hex color used for gallery card accent/highlight.
    /// </summary>
    [MaxLength(20)]
    public string? AccentColor { get; set; }

    /// <summary>
    /// URL to the preset preview screenshot.
    /// </summary>
    [MaxLength(500)]
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// Whether this is a system-built-in preset (cannot be deleted by admins).
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// The tenant that owns this preset (null for system presets).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// The admin who created this preset (null for system presets).
    /// </summary>
    public Guid? CreatedByAdminId { get; set; }

    /// <summary>
    /// Display order for sorting (lower = first).
    /// </summary>
    public int DisplayOrder { get; set; }

    /// <summary>
    /// Whether the preset is active and visible.
    /// </summary>
    public new bool IsActive { get; set; } = true;

    /// <summary>
    /// JSON array of tags for search/filtering (e.g., ["dark","modern","minimal"]).
    /// </summary>
    [MaxLength(500)]
    public string? TagsJson { get; set; }

    // Navigation
    /// <summary>Navigation property to the owning tenant, or null for system presets.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
