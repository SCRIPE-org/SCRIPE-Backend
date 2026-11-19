namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request to create or update a theme (system admin only).
/// </summary>
public record UpsertThemeRequest
{
    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = null!;

    /// <summary>Gets the unique URL-friendly slug identifier.</summary>
    public string Slug { get; init; } = null!;

    /// <summary>Gets the descriptive summary text.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the extended marketing or technical description shown on the theme detail view.</summary>
    public string? LongDescription { get; init; }

    /// <summary>Gets the author or creator display name for the theme.</summary>
    public string? AuthorName { get; init; }

    /// <summary>Gets the semantic version string.</summary>
    public string? Version { get; init; }

    /// <summary>Gets the category grouping name.</summary>
    public string? Category { get; init; }

    /// <summary>Gets the target industry or vertical for which the theme is tailored.</summary>
    public string? TargetIndustry { get; init; }

    /// <summary>Gets the array of descriptive filter tags.</summary>
    public string[]? Tags { get; init; }

    /// <summary>Gets the preview image URL displayed in gallery detail views.</summary>
    public string? PreviewImageUrl { get; init; }

    /// <summary>Gets the dark-mode preview screenshot URL for the theme detail view.</summary>
    public string? PreviewDarkImageUrl { get; init; }

    /// <summary>Gets the compact thumbnail image URL for gallery card previews.</summary>
    public string? ThumbnailImageUrl { get; init; }

    /// <summary>Gets additional preview screenshot URLs showcasing theme states.</summary>
    public string[]? Screenshots { get; init; }

    /// <summary>Gets the primary accent color associated with the preset or theme.</summary>
    public string? AccentColor { get; init; }

    /// <summary>Gets the full serialized theme token configuration JSON payload.</summary>
    public string? ThemeDataJson { get; init; }

    /// <summary>Gets the schema version of the serialized theme JSON structure.</summary>
    public int ThemeSchemaVersion { get; init; } = 1;

    /// <summary>Gets a value indicating whether the theme is available at no extra cost.</summary>
    public bool IsFree { get; init; } = true;

    /// <summary>Gets the pricing model classification (e.g., Free, Paid, Edition).</summary>
    public string PricingType { get; init; } = "Free";

    /// <summary>Gets the minimum subscription edition tier required to include the theme.</summary>
    public int MinTierLevel { get; init; } = 0;

    /// <summary>Gets a value indicating whether lower-tier tenants can purchase the theme individually.</summary>
    public bool IsAlsoBuyable { get; init; } = false;

    /// <summary>Gets the one-time purchase price, if buyable.</summary>
    public decimal? Price { get; init; }

    /// <summary>Gets the ISO 4217 currency code for the theme price.</summary>
    public string? PriceCurrency { get; init; }

    /// <summary>Gets the sort order used when rendering gallery listings.</summary>
    public int DisplayOrder { get; init; } = 0;

    /// <summary>Gets a value indicating whether the theme is highlighted as featured.</summary>
    public bool IsFeatured { get; init; } = false;

    /// <summary>Gets the optional UTC expiration timestamp for featured gallery placement.</summary>
    public DateTime? FeaturedUntil { get; init; }

    /// <summary>Gets a value indicating whether the theme carries a New release badge.</summary>
    public bool IsNew { get; init; } = false;

    /// <summary>Gets the compatible login layout identifiers JSON or comma-separated list.</summary>
    public string? CompatibleLayouts { get; init; }

    /// <summary>Gets a value indicating whether the theme supports dark mode variants.</summary>
    public bool HasDarkMode { get; init; } = false;

    /// <summary>Gets a value indicating whether the theme includes accessibility-tuned contrast presets.</summary>
    public bool HasAccessibilityPreset { get; init; } = false;

    /// <summary>Gets a value indicating whether the theme includes customizable content blocks.</summary>
    public bool HasContentBlocks { get; init; } = false;

    /// <summary>Gets a value indicating whether the item is a protected system built-in.</summary>
    public bool IsSystem { get; init; } = false;

    /// <summary>
    /// Gets or sets the optimistic concurrency token for concurrent update protection.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
