using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Theme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Theme Marketplace endpoints for browsing, previewing, applying, and managing login themes.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Customization")]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class ThemesController : ControllerBase
{
    private readonly ISender _mediator;

    public ThemesController(ISender mediator)
    {
        _mediator = mediator;
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    //  MARKETPLACE QUERIES (any authenticated admin)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Browse the theme marketplace with filtering, search, and pagination.
    /// All filtering, sorting, and per-admin enrichment computed server-side.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ThemeCardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetThemes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? search = null,
        [FromQuery] string? category = null,
        [FromQuery] string? targetIndustry = null,
        [FromQuery] string? tags = null,
        [FromQuery] bool? isFree = null,
        [FromQuery] bool? hasDarkMode = null,
        [FromQuery] bool? hasAccessibility = null,
        [FromQuery] bool? isFeatured = null,
        [FromQuery] string? compatibleLayout = null,
        [FromQuery] string sortBy = "popular"
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var tagArray = string.IsNullOrWhiteSpace(tags)
            ? null
            : tags.Split(',', StringSplitOptions.RemoveEmptyEntries);

        var query = new GetThemeMarketplaceQuery(
            page,
            pageSize,
            search,
            category,
            targetIndustry,
            tagArray,
            isFree,
            hasDarkMode,
            hasAccessibility,
            isFeatured,
            compatibleLayout,
            sortBy
        );

        var result = await _mediator.Send(query);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get featured themes for the hero carousel.
    /// Returns up to 6 curated themes.
    /// </summary>
    [HttpGet("featured")]
    [ProducesResponseType(typeof(IReadOnlyList<ThemeCardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeaturedThemes([FromQuery] int limit = 6)
    {
        var result = await _mediator.Send(new GetFeaturedThemesQuery(limit));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get full theme detail by slug for preview modal.
    /// Includes ThemeDataJson for live preview rendering.
    /// </summary>
    [HttpGet("{slug}")]
    [ProducesResponseType(typeof(ThemeDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetThemeBySlug(string slug)
    {
        var result = await _mediator.Send(new GetThemeDetailQuery(slug));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get current admin's favorited themes.
    /// </summary>
    [HttpGet("favorites")]
    [ProducesResponseType(typeof(PagedResult<ThemeCardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyFavoriteThemes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(new GetMyFavoriteThemesQuery(page, pageSize));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    //  THEME APPLICATION (branding.manage or tenant_settings.update)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Apply a theme to the current tenant's draft branding.
    /// Does NOT auto-publish — the tenant must publish via the customization studio.
    /// All business logic (edition check, merge, usage tracking) is server-side.
    /// </summary>
    [HttpPost("{slug}/apply")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApplyTheme(
        string slug,
        [FromBody] ApplyThemeRequest? request = null
    )
    {
        var command = new ApplyThemeCommand(slug, request?.MergeWithCurrent ?? false);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Toggle favorite on a theme for the current admin.
    /// Atomically updates the favorite count.
    /// </summary>
    [HttpPost("{slug}/favorite")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleFavorite(string slug)
    {
        var result = await _mediator.Send(new ToggleThemeFavoriteCommand(slug));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    //  THEME MANAGEMENT (system admin only)
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Create a new theme in the marketplace.
    /// System admin only.
    /// </summary>
    [HttpPost]
    [PermissionRequired("themes.create")]
    [ProducesResponseType(typeof(ThemeDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateTheme([FromBody] UpsertThemeRequest request)
    {
        var command = new CreateThemeCommand(
            request.Name,
            request.Slug,
            request.Description,
            request.LongDescription,
            request.AuthorName,
            request.Version,
            request.Category,
            request.TargetIndustry,
            request.Tags,
            request.PreviewImageUrl,
            request.PreviewDarkImageUrl,
            request.ThumbnailImageUrl,
            request.Screenshots,
            request.AccentColor,
            request.ThemeDataJson,
            request.ThemeSchemaVersion,
            request.IsFree,
            request.PricingType,
            request.MinTierLevel,
            request.IsAlsoBuyable,
            request.Price,
            request.PriceCurrency,
            request.DisplayOrder,
            request.IsFeatured,
            request.FeaturedUntil,
            request.IsNew,
            request.CompatibleLayouts,
            request.HasDarkMode,
            request.HasAccessibilityPreset,
            request.HasContentBlocks,
            request.IsSystem
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GetThemeBySlug),
                new { slug = result.Value.Slug },
                result.Value
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing theme. Partial update — only non-null fields are changed.
    /// System admin only.
    /// </summary>
    [HttpPut("{slug}")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateTheme(string slug, [FromBody] UpsertThemeRequest request)
    {
        var command = new UpdateThemeCommand(
            slug,
            request.Name,
            request.Description,
            request.LongDescription,
            request.AuthorName,
            request.Version,
            request.Category,
            request.TargetIndustry,
            request.Tags,
            request.PreviewImageUrl,
            request.PreviewDarkImageUrl,
            request.ThumbnailImageUrl,
            request.Screenshots,
            request.AccentColor,
            request.ThemeDataJson,
            request.ThemeSchemaVersion,
            request.IsFree,
            request.PricingType,
            request.MinTierLevel,
            request.IsAlsoBuyable,
            request.Price,
            request.PriceCurrency,
            request.DisplayOrder,
            request.IsFeatured,
            request.FeaturedUntil,
            request.IsNew,
            request.CompatibleLayouts,
            request.HasDarkMode,
            request.HasAccessibilityPreset,
            request.HasContentBlocks,
            request.IsSystem
        );

        var result = await _mediator.Send(command);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Soft-delete a theme (set IsActive = false).
    /// System themes cannot be deleted.
    /// System admin only.
    /// </summary>
    [HttpDelete("{slug}")]
    [PermissionRequired("themes.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteTheme(string slug)
    {
        var result = await _mediator.Send(new DeleteThemeCommand(slug));

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Deprecate a theme with a notice and optional replacement slug.
    /// Deprecated themes remain visible but cannot be newly applied.
    /// System admin only.
    /// </summary>
    [HttpPost("{slug}/deprecate")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeprecateTheme(
        string slug,
        [FromBody] DeprecateThemeRequest request
    )
    {
        var command = new DeprecateThemeCommand(
            slug,
            request.DeprecationNotice,
            request.ReplacedBySlug
        );
        var result = await _mediator.Send(command);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Duplicate a theme with a new slug (for creating variants).
    /// System admin only.
    /// </summary>
    [HttpPost("{slug}/duplicate")]
    [PermissionRequired("themes.create")]
    [ProducesResponseType(typeof(ThemeDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DuplicateTheme(
        string slug,
        [FromBody] DuplicateThemeRequest request
    )
    {
        var command = new DuplicateThemeCommand(slug, request.NewSlug, request.NewName);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? CreatedAtAction(
                nameof(GetThemeBySlug),
                new { slug = result.Value.Slug },
                result.Value
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Bulk reorder themes in the marketplace gallery.
    /// System admin only.
    /// </summary>
    [HttpPut("reorder")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReorderThemes([FromBody] ReorderThemesRequest request)
    {
        var command = new ReorderThemesCommand(request.SlugToDisplayOrder);
        var result = await _mediator.Send(command);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}

// â”€â”€â”€ Request DTOs (API layer only) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// Represents the DuplicateThemeRequest type.
/// </summary>
public record DuplicateThemeRequest
{
    public string NewSlug { get; init; } = null!;
    public string NewName { get; init; } = null!;
}

/// <summary>
/// Represents the ReorderThemesRequest type.
/// </summary>
public record ReorderThemesRequest
{
    public Dictionary<string, int> SlugToDisplayOrder { get; init; } = new();
}
