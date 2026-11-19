namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Gallery card DTO — lightweight for grid rendering.
/// All enrichment (IsFavorited, IsApplied, IsAvailable) computed server-side.
/// </summary>
public record ThemeCardDto
{
    /// <summary>Gets the unique identifier for the item.</summary>
    public string Id { get; init; } = null!;

    /// <summary>Gets the unique URL-friendly slug identifier.</summary>
    public string Slug { get; init; } = null!;

    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = null!;

    /// <summary>Gets the descriptive summary text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the category grouping name.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the target industry or vertical for which the theme is tailored.</summary>
    public string? TargetIndustry { get; init; }

    /// <summary>Gets the compact thumbnail image URL for gallery card previews.</summary>
    public string? ThumbnailImageUrl { get; init; }

    /// <summary>Gets the primary accent color associated with the preset or theme.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Gets the array of descriptive filter tags.</summary>
    public string[]? Tags { get; init; }

    /// <summary>Gets a value indicating whether the theme is available at no extra cost.</summary>
    public bool IsFree { get; init; }

    /// <summary>Gets the pricing model classification (e.g., Free, Paid, Edition).</summary>
    public string PricingType { get; init; } = "Free";

    /// <summary>Gets the minimum subscription edition tier required to include the theme.</summary>
    public int MinTierLevel { get; init; }

    /// <summary>Gets a value indicating whether lower-tier tenants can purchase the theme individually.</summary>
    public bool IsAlsoBuyable { get; init; }

    /// <summary>Gets the one-time purchase price, if buyable.</summary>
    public decimal? Price { get; init; }

    /// <summary>Gets the ISO 4217 currency code for the theme price.</summary>
    public string? PriceCurrency { get; init; }

    /// <summary>Gets a value indicating whether the item is a protected system built-in.</summary>
    public bool IsSystem { get; init; }

    /// <summary>Gets a value indicating whether the theme is highlighted as featured.</summary>
    public bool IsFeatured { get; init; }

    /// <summary>Gets a value indicating whether the theme carries a New release badge.</summary>
    public bool IsNew { get; init; }

    /// <summary>Gets a value indicating whether the theme supports dark mode variants.</summary>
    public bool HasDarkMode { get; init; }

    /// <summary>Gets a value indicating whether the theme includes accessibility-tuned contrast presets.</summary>
    public bool HasAccessibilityPreset { get; init; }

    /// <summary>Gets a value indicating whether the theme includes customizable content blocks.</summary>
    public bool HasContentBlocks { get; init; }

    /// <summary>Gets the total number of tenants actively using the theme.</summary>
    public int UsageCount { get; init; }

    /// <summary>Gets the total number of likes or favorites recorded for the theme.</summary>
    public int LikeCount { get; init; }

    /// <summary>Gets the author or creator display name for the theme.</summary>
    public string? AuthorName { get; init; }

    /// <summary>Gets the semantic version string.</summary>
    public string? Version { get; init; }

    /// <summary>Gets the UTC timestamp when the theme was published.</summary>
    public DateTime? PublishedAt { get; init; }

    /// <summary>Gets an optional deprecation notice message shown to administrators.</summary>
    public string? DeprecationNotice { get; init; }

    // ── Per-requesting-admin enrichment (computed server-side) ──
    /// <summary>Gets a value indicating whether the requesting administrator has favorited this theme.</summary>
    public bool IsFavorited { get; init; }

    /// <summary>Gets a value indicating whether this theme is currently applied to the tenant.</summary>
    public bool IsApplied { get; init; }

    /// <summary>Gets a value indicating whether the current tenant is entitled to apply this theme.</summary>
    public bool IsAvailable { get; init; }

    /// <summary>Gets a value indicating whether the current tenant can purchase this theme.</summary>
    public bool IsBuyable { get; init; } // Can this be purchased?

    /// <summary>Gets a value indicating whether the current tenant has already purchased this theme.</summary>
    public bool IsPurchased { get; init; } // Has this tenant already bought it?

    /// <summary>Gets a value indicating whether this theme is included in the tenant's active edition.</summary>
    public bool IsIncluded { get; init; } // Is it included via edition tier?
}
