using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Create a new theme in the marketplace.
/// All validation (slug uniqueness, data schema) done server-side.
/// Requires: system admin.
/// </summary>
public sealed record CreateThemeCommand(
    string Name,
    string Slug,
    string? Description,
    string? LongDescription,
    string? AuthorName,
    string? Version,
    string? Category,
    string? TargetIndustry,
    string[]? Tags,
    string? PreviewImageUrl,
    string? PreviewDarkImageUrl,
    string? ThumbnailImageUrl,
    string[]? Screenshots,
    string? AccentColor,
    string? ThemeDataJson,
    int ThemeSchemaVersion,
    bool IsFree,
    string PricingType,
    int MinTierLevel,
    bool IsAlsoBuyable,
    decimal? Price,
    string? PriceCurrency,
    int DisplayOrder,
    bool IsFeatured,
    DateTime? FeaturedUntil,
    bool IsNew,
    string? CompatibleLayouts,
    bool HasDarkMode,
    bool HasAccessibilityPreset,
    bool HasContentBlocks,
    bool IsSystem
) : ICommand<ThemeDetailDto>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a theme is created.</summary>
    public string[] CachePrefixesToInvalidate => ["Themes:"];
}
