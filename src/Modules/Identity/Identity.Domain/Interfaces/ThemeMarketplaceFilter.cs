namespace Identity.Domain.Interfaces;

/// <summary>
/// Filter object for marketplace theme queries.
/// All filtering is performed server-side in the repository.
/// </summary>
public record ThemeMarketplaceFilter
{
    /// <summary>
    /// Full-text search across Name, Description, and Tags.
    /// </summary>
    public string? Search { get; init; }

    /// <summary>
    /// Filter by category (e.g., "corporate", "creative", "minimal").
    /// </summary>
    public string? Category { get; init; }

    /// <summary>
    /// Filter by target industry (e.g., "healthcare", "finance").
    /// </summary>
    public string? TargetIndustry { get; init; }

    /// <summary>
    /// Filter by tags (theme must match at least one).
    /// </summary>
    public string[]? Tags { get; init; }

    /// <summary>
    /// Tenant's edition tier level (int). Used for EditionGated theme filtering.
    /// Null = show all themes (no tier-based filtering, e.g. system admin).
    /// </summary>
    public int? TenantTierLevel { get; init; }

    /// <summary>
    /// Filter for free-only themes.
    /// </summary>
    public bool? IsFree { get; init; }

    /// <summary>
    /// Filter for themes with dark mode support.
    /// </summary>
    public bool? HasDarkMode { get; init; }

    /// <summary>
    /// Filter for WCAG-accessible themes.
    /// </summary>
    public bool? HasAccessibility { get; init; }

    /// <summary>
    /// Filter for featured themes only.
    /// </summary>
    public bool? IsFeatured { get; init; }

    /// <summary>
    /// Filter for themes compatible with a specific layout.
    /// </summary>
    public string? CompatibleLayout { get; init; }

    /// <summary>
    /// Sort order: "popular" (default), "newest", "name", "usage", "likes".
    /// </summary>
    public string SortBy { get; init; } = "popular";
}
