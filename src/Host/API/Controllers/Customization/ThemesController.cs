using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Theme;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Theme;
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
public sealed partial class ThemesController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemesController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public ThemesController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════════
    //  MARKETPLACE QUERIES (any authenticated admin)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Browses the theme marketplace with filtering, search, sorting, and pagination.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional search term.</param>
    /// <param name="category">Optional theme category filter.</param>
    /// <param name="targetIndustry">Optional target industry filter.</param>
    /// <param name="tags">Optional comma-separated tag filter.</param>
    /// <param name="isFree">Optional filter for free vs. paid themes.</param>
    /// <param name="hasDarkMode">Optional filter for dark-mode support.</param>
    /// <param name="hasAccessibility">Optional filter for accessibility preset support.</param>
    /// <param name="isFeatured">Optional filter for featured themes.</param>
    /// <param name="compatibleLayout">Optional compatible login layout filter.</param>
    /// <param name="sortBy">Sort criterion (default: popular).</param>
    /// <returns>A paginated list of marketplace theme cards.</returns>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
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
    /// Gets featured themes for the hero carousel.
    /// </summary>
    /// <param name="limit">Maximum number of featured themes to return, clamped to 1..100.</param>
    /// <returns>A curated list of featured theme cards.</returns>
    [HttpGet("featured")]
    [ProducesResponseType(typeof(IReadOnlyList<ThemeCardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeaturedThemes([FromQuery] int limit = 6)
    {
        limit = Math.Clamp(limit, 1, 100);
        var result = await _mediator.Send(new GetFeaturedThemesQuery(limit));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets full theme details by slug including ThemeDataJson for live preview rendering.
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>The full theme detail payload.</returns>
    [HttpGet("{slug}")]
    [ProducesResponseType(typeof(ThemeDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetThemeBySlug(string slug)
    {
        var result = await _mediator.Send(new GetThemeDetailQuery(slug));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the current admin's favorited themes.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <returns>A paginated list of favorited theme cards.</returns>
    [HttpGet("favorites")]
    [ProducesResponseType(typeof(PagedResult<ThemeCardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFavoriteThemes(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(new GetFavoriteThemesQuery(page, pageSize));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════════
    //  THEME APPLICATION (branding.manage or tenant_settings.update)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Applies a theme to the current tenant's draft branding without auto-publishing.
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <param name="request">Optional apply options specifying whether to merge with current branding.</param>
    /// <returns>No content when the theme is applied to draft branding.</returns>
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
    /// Toggles favorite status on a theme for the current admin and updates its favorite count atomically.
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>No content when the favorite state is toggled.</returns>
    [HttpPost("{slug}/favorite")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ToggleFavorite(string slug)
    {
        var result = await _mediator.Send(new ToggleThemeFavoriteCommand(slug));
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
