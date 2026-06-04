namespace Identity.Application.DTOs.Tenant;

// ═══════════════════════════════════════════════════════════
// THEME MARKETPLACE DTOs
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Gallery card DTO — lightweight for grid rendering.
/// All enrichment (IsFavorited, IsApplied, IsAvailable) computed server-side.
/// </summary>
public record ThemeCardDto
{
    public string Id { get; init; } = null!;
    public string Slug { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? Category { get; init; }
    public string? TargetIndustry { get; init; }
    public string? ThumbnailImageUrl { get; init; }
    public string? AccentColor { get; init; }
    public string[]? Tags { get; init; }
    public bool IsFree { get; init; }
    public string PricingType { get; init; } = "Free";
    public int MinTierLevel { get; init; }
    public bool IsAlsoBuyable { get; init; }
    public decimal? Price { get; init; }
    public string? PriceCurrency { get; init; }
    public bool IsSystem { get; init; }
    public bool IsFeatured { get; init; }
    public bool IsNew { get; init; }
    public bool HasDarkMode { get; init; }
    public bool HasAccessibilityPreset { get; init; }
    public bool HasContentBlocks { get; init; }
    public int UsageCount { get; init; }
    public int LikeCount { get; init; }
    public string? AuthorName { get; init; }
    public string? Version { get; init; }
    public DateTime? PublishedAt { get; init; }
    public string? DeprecationNotice { get; init; }

    // ── Per-requesting-admin enrichment (computed server-side) ──
    public bool IsFavorited { get; init; }
    public bool IsApplied { get; init; }
    public bool IsAvailable { get; init; }
    public bool IsBuyable { get; init; }     // Can this be purchased?
    public bool IsPurchased { get; init; }   // Has this tenant already bought it?
    public bool IsIncluded { get; init; }    // Is it included via edition tier?
}

/// <summary>
/// Full theme detail DTO — includes ThemeDataJson for live preview.
/// </summary>
public record ThemeDetailDto : ThemeCardDto
{
    public string? LongDescription { get; init; }
    public string? PreviewImageUrl { get; init; }
    public string? PreviewDarkImageUrl { get; init; }
    public string[]? Screenshots { get; init; }
    public string? CompatibleLayouts { get; init; }
    public string? ThemeDataJson { get; init; }
    public int ThemeSchemaVersion { get; init; }
    public string? ReplacedBySlug { get; init; }
    public int DisplayOrder { get; init; }
}

/// <summary>
/// Request to create or update a theme (system admin only).
/// </summary>
public record UpsertThemeRequest
{
    public string Name { get; init; } = null!;
    public string Slug { get; init; } = null!;
    public string? Description { get; init; }
    public string? LongDescription { get; init; }
    public string? AuthorName { get; init; }
    public string? Version { get; init; }
    public string? Category { get; init; }
    public string? TargetIndustry { get; init; }
    public string[]? Tags { get; init; }
    public string? PreviewImageUrl { get; init; }
    public string? PreviewDarkImageUrl { get; init; }
    public string? ThumbnailImageUrl { get; init; }
    public string[]? Screenshots { get; init; }
    public string? AccentColor { get; init; }
    public string? ThemeDataJson { get; init; }
    public int ThemeSchemaVersion { get; init; } = 1;
    public bool IsFree { get; init; } = true;
    public string PricingType { get; init; } = "Free";
    public int MinTierLevel { get; init; } = 0;
    public bool IsAlsoBuyable { get; init; } = false;
    public decimal? Price { get; init; }
    public string? PriceCurrency { get; init; }
    public int DisplayOrder { get; init; } = 0;
    public bool IsFeatured { get; init; } = false;
    public DateTime? FeaturedUntil { get; init; }
    public bool IsNew { get; init; } = false;
    public string? CompatibleLayouts { get; init; }
    public bool HasDarkMode { get; init; } = false;
    public bool HasAccessibilityPreset { get; init; } = false;
    public bool HasContentBlocks { get; init; } = false;
    public bool IsSystem { get; init; } = false;
}

/// <summary>
/// Request to apply a theme to the current tenant's draft.
/// MergeWithCurrent controls whether the theme replaces the draft entirely
/// or is deep-merged (preserving blocks, a11y, custom CSS).
/// All merge logic is computed server-side.
/// </summary>
public record ApplyThemeRequest
{
    /// <summary>
    /// If true, deep-merge theme tokens over current draft (preserves blocks, a11y, CSS).
    /// If false (default), replaces the entire draft with the theme snapshot.
    /// </summary>
    public bool MergeWithCurrent { get; init; } = false;
}

/// <summary>
/// Request to deprecate a theme (system admin only).
/// </summary>
public record DeprecateThemeRequest
{
    public string? DeprecationNotice { get; init; }
    public string? ReplacedBySlug { get; init; }
}
