using System.ComponentModel.DataAnnotations;

namespace Identity.Domain.Entities;

/// <summary>
/// Login theme template for the theme marketplace.
/// Contains a complete set of tokens + layout + blocks as a versioned snapshot.
/// ThemeDataJson is copy-on-apply — tenants get a snapshot, not a live reference.
/// </summary>
public class LoginTheme : AuditableEntity<Guid>
{
    /// <summary>
    /// Display name of the theme (e.g., "Corporate Blue").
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
    /// Short description of the theme.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Theme category for marketplace filtering (e.g., "corporate", "creative", "minimal").
    /// </summary>
    [MaxLength(50)]
    public string? Category { get; set; }

    /// <summary>
    /// URL to the full-size theme preview image.
    /// </summary>
    [MaxLength(500)]
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// URL to the theme thumbnail for gallery display.
    /// </summary>
    [MaxLength(500)]
    public string? ThumbnailImageUrl { get; set; }

    /// <summary>
    /// Complete theme configuration: tokens, layout, content blocks, backgrounds.
    /// Versioned JSON snapshot. Copy-on-apply to tenant settings.
    /// </summary>
    [MaxLength(20000)]
    public string? ThemeDataJson { get; set; }

    /// <summary>
    /// Schema version of the ThemeDataJson. Used for compatibility checking
    /// and migration when applying to tenants.
    /// </summary>
    public int ThemeSchemaVersion { get; set; } = 1;

    /// <summary>
    /// Whether this theme is free for all editions.
    /// </summary>
    public bool IsFree { get; set; } = true;

    /// <summary>
    /// Minimum edition required to use this theme (null = free for all).
    /// E.g., "starter", "professional", "enterprise".
    /// </summary>
    [MaxLength(50)]
    public string? RequiredEdition { get; set; }

    /// <summary>
    /// Display order in the marketplace gallery.
    /// </summary>
    public int DisplayOrder { get; set; } = 0;

    /// <summary>
    /// Whether this theme is active and visible in the marketplace.
    /// Deprecated themes set to false — existing tenant applications preserved.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether this is a system/built-in theme (cannot be deleted).
    /// </summary>
    public bool IsSystem { get; set; } = false;

    /// <summary>
    /// Number of tenants currently using this theme.
    /// </summary>
    public int UsageCount { get; set; } = 0;
}
