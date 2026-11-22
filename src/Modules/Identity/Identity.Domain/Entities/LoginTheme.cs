using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Login theme template for the theme marketplace.
/// Contains a complete set of tokens + layout + blocks as a versioned snapshot.
/// ThemeDataJson is copy-on-apply — tenants get a snapshot, not a live reference.
/// </summary>
public class LoginTheme : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    // ===== CORE IDENTITY =====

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
    /// Short description for gallery cards (plain text).
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Long description for detail view (supports markdown).
    /// </summary>
    [MaxLength(2000)]
    public string? LongDescription { get; set; }

    /// <summary>
    /// Theme author name (e.g., "SCRIPE Design Team").
    /// </summary>
    [MaxLength(200)]
    public string? AuthorName { get; set; }

    /// <summary>
    /// Semantic version of the theme (e.g., "1.0.0").
    /// </summary>
    [MaxLength(20)]
    public string? Version { get; set; } = "1.0.0";

    // ===== CLASSIFICATION =====

    /// <summary>
    /// Theme category for marketplace filtering (e.g., "corporate", "creative", "minimal").
    /// </summary>
    [MaxLength(50)]
    public string? Category { get; set; }

    /// <summary>
    /// Target industry for cross-filtering (e.g., "healthcare", "finance", "tech").
    /// </summary>
    [MaxLength(50)]
    public string? TargetIndustry { get; set; }

    /// <summary>
    /// JSON array of tags for search and filtering (e.g., ["modern","dark","accessible"]).
    /// </summary>
    [MaxLength(500)]
    public string? TagsJson { get; set; }

    // ===== VISUAL ASSETS =====

    /// <summary>
    /// URL to the full-size theme preview image (light mode).
    /// </summary>
    [MaxLength(500)]
    public string? PreviewImageUrl { get; set; }

    /// <summary>
    /// URL to the full-size theme preview image (dark mode).
    /// </summary>
    [MaxLength(500)]
    public string? PreviewDarkImageUrl { get; set; }

    /// <summary>
    /// URL to the theme thumbnail for gallery card display.
    /// </summary>
    [MaxLength(500)]
    public string? ThumbnailImageUrl { get; set; }

    /// <summary>
    /// JSON array of additional screenshot URLs for the detail carousel.
    /// </summary>
    [MaxLength(2000)]
    public string? ScreenshotsJson { get; set; }

    /// <summary>
    /// Theme accent color (hex) used for gallery card border/highlight.
    /// </summary>
    [MaxLength(20)]
    public string? AccentColor { get; set; }

    // ===== THEME DATA =====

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

    // ===== PRICING & EDITION GATING =====

    /// <summary>
    /// Whether this theme is free for all editions (convenience flag = PricingType.Free).
    /// </summary>
    public bool IsFree { get; set; } = true;

    /// <summary>Pricing model for this theme.</summary>
    public ThemePricingType PricingType { get; set; } = ThemePricingType.Free;

    /// <summary>
    /// Minimum edition tier level required (only for EditionGated themes).
    /// 0 = free tier, 1+ = higher tiers. Ignored for Free/StandaloneOnly.
    /// </summary>
    public int MinTierLevel { get; set; }

    /// <summary>
    /// Whether this EditionGated theme can ALSO be bought individually.
    /// Allows tenants without the right edition to purchase access.
    /// Only meaningful when PricingType == EditionGated.
    /// </summary>
    public bool IsAlsoBuyable { get; set; }

    /// <summary>
    /// One-time purchase price. Required for StandaloneOnly themes and
    /// EditionGated themes where IsAlsoBuyable == true. Null for Free.
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Price currency code (e.g., "USD"). Required when Price is set.
    /// </summary>
    [MaxLength(3)]
    public string? PriceCurrency { get; set; }

    // ===== MARKETPLACE FEATURES =====

    /// <summary>
    /// Display order in the marketplace gallery (lower = first).
    /// </summary>
    public int DisplayOrder { get; set; }

    /// <summary>
    /// Whether this theme is curated/featured in the hero carousel.
    /// </summary>
    public bool IsFeatured { get; set; }

    /// <summary>
    /// Auto-expire featured status after this date (null = no expiry).
    /// Feature flag is cleared server-side when expired.
    /// </summary>
    public DateTime? FeaturedUntil { get; set; }

    /// <summary>
    /// Whether this theme displays a "NEW" badge in the gallery.
    /// </summary>
    public bool IsNew { get; set; }

    /// <summary>
    /// Number of admins who have favorited/liked this theme.
    /// Denormalized counter — updated atomically on favorite toggle.
    /// </summary>
    public int LikeCount { get; set; }

    /// <summary>
    /// Number of tenants that have applied this theme.
    /// Incremented on apply, never decremented.
    /// </summary>
    public int UsageCount { get; set; }

    // ===== COMPATIBILITY =====

    /// <summary>
    /// Comma-separated list of compatible layout slugs, or "*" for all.
    /// E.g., "split-right,magazine,overlay" or "*".
    /// </summary>
    [MaxLength(500)]
    public string? CompatibleLayouts { get; set; }

    /// <summary>
    /// Whether the theme includes a dark mode palette (split theme mode).
    /// </summary>
    public bool HasDarkMode { get; set; }

    /// <summary>
    /// Whether the theme ships with WCAG-optimized accessibility tokens.
    /// </summary>
    public bool HasAccessibilityPreset { get; set; }

    /// <summary>
    /// Whether the theme includes pre-configured content block data.
    /// </summary>
    public bool HasContentBlocks { get; set; }

    // ===== LIFECYCLE =====

    /// <summary>
    /// Whether this theme is active and visible in the marketplace.
    /// Soft-deleted themes set to false — existing tenant applications preserved.
    /// </summary>
    public new bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether this is a system/built-in theme (cannot be deleted by admins).
    /// </summary>
    public bool IsSystem { get; set; }

    /// <summary>
    /// When the theme was first published to the marketplace.
    /// </summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>
    /// When the theme was deprecated (null = not deprecated).
    /// Deprecated themes remain visible with a notice but cannot be newly applied.
    /// </summary>
    public DateTime? DeprecatedAt { get; set; }

    /// <summary>
    /// Human-readable deprecation notice (e.g., "Use Corporate Blue v2 instead").
    /// </summary>
    [MaxLength(500)]
    public string? DeprecationNotice { get; set; }

    /// <summary>
    /// Slug of the replacement theme (migration path for deprecated themes).
    /// </summary>
    [MaxLength(100)]
    public string? ReplacedBySlug { get; set; }

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
