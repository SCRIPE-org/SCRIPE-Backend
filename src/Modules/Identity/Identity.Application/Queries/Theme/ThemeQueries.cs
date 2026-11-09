using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;

// ═══════════════════════════════════════════════════════════
// THEME MARKETPLACE QUERIES
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Get paginated marketplace themes with filtering and sorting.
/// All filtering, edition gating, and enrichment computed server-side.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetThemeMarketplaceQuery(
    int Page = 1,
    int PageSize = 12,
    string? Search = null,
    string? Category = null,
    string? TargetIndustry = null,
    string[]? Tags = null,
    bool? IsFree = null,
    bool? HasDarkMode = null,
    bool? HasAccessibility = null,
    bool? IsFeatured = null,
    string? CompatibleLayout = null,
    string SortBy = "popular"
) : IQuery<Result<PagedResult<ThemeCardDto>>>;

/// <summary>
/// Get featured themes for the hero carousel.
/// Returns up to 6 curated themes, auto-filtering expired features.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetFeaturedThemesQuery(int Limit = 6)
    : IQuery<Result<IReadOnlyList<ThemeCardDto>>>;

/// <summary>
/// Get full theme detail by slug (for preview modal).
/// Includes ThemeDataJson for live preview rendering.
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetThemeDetailQuery(string Slug) : IQuery<Result<ThemeDetailDto>>;

/// <summary>
/// Get admin's favorited themes (paginated).
/// Requires: any authenticated admin.
/// </summary>
public sealed record GetMyFavoriteThemesQuery(int Page = 1, int PageSize = 12)
    : IQuery<Result<PagedResult<ThemeCardDto>>>;

// ═══════════════════════════════════════════════════════════
// THEME MARKETPLACE COMMANDS
// ═══════════════════════════════════════════════════════════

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
) : ICommand<ThemeDetailDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Update an existing theme.
/// All validation (slug uniqueness, data schema) done server-side.
/// Requires: system admin.
/// </summary>
public sealed record UpdateThemeCommand(
    string Slug,
    string? Name,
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
    int? ThemeSchemaVersion,
    bool? IsFree,
    string? PricingType,
    int? MinTierLevel,
    bool? IsAlsoBuyable,
    decimal? Price,
    string? PriceCurrency,
    int? DisplayOrder,
    bool? IsFeatured,
    DateTime? FeaturedUntil,
    bool? IsNew,
    string? CompatibleLayouts,
    bool? HasDarkMode,
    bool? HasAccessibilityPreset,
    bool? HasContentBlocks,
    bool? IsSystem
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Soft-delete a theme (set IsActive = false).
/// System themes cannot be deleted.
/// Requires: system admin.
/// </summary>
public sealed record DeleteThemeCommand(string Slug) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Deprecate a theme with a notice and optional replacement slug.
/// Deprecated themes remain visible but cannot be newly applied.
/// Requires: system admin.
/// </summary>
public sealed record DeprecateThemeCommand(
    string Slug,
    string? DeprecationNotice,
    string? ReplacedBySlug
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Apply a theme to the current tenant's draft branding.
/// Core flow: Copy ThemeDataJson → DraftBrandingJson with optional merge mode.
/// All merge logic, edition validation, and usage tracking done server-side.
/// Does NOT auto-publish — tenant must still publish via PublishTenantBrandingCommand.
/// Requires: branding.manage permission (or tenant_settings.update).
/// </summary>
public sealed record ApplyThemeCommand(
    string Slug,
    bool MergeWithCurrent = false,
    Guid? TargetTenantId = null
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Toggle favorite on a theme for the current admin.
/// Atomically updates LikeCount on the theme.
/// Requires: any authenticated admin.
/// </summary>
public sealed record ToggleThemeFavoriteCommand(string Slug) : ICommand, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Duplicate a theme with a new slug (for creating variants).
/// Requires: system admin.
/// </summary>
public sealed record DuplicateThemeCommand(string SourceSlug, string NewSlug, string NewName)
    : ICommand<ThemeDetailDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Bulk reorder themes in the marketplace gallery.
/// Requires: system admin.
/// </summary>
public sealed record ReorderThemesCommand(Dictionary<string, int> SlugToDisplayOrder)
    : ICommand,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
