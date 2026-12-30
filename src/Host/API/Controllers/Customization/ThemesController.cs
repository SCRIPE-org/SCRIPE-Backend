using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Theme Marketplace endpoints returning deterministic HTTP 410 Gone responses because the
/// legacy theme marketplace is retired (SCRIPE-832 / UX-DEC-07-D).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Customization")]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed partial class ThemesController : ControllerBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ThemesController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender (retained for DI compatibility).</param>
    public ThemesController(ISender mediator)
    {
        _ = mediator;
    }

    private IActionResult ThemeMarketplaceGone(string message) =>
        StatusCode(
            StatusCodes.Status410Gone,
            new
            {
                statusCode = StatusCodes.Status410Gone,
                errorCode = "Theme.MarketplaceRetired",
                message,
                errors = (object?)null,
            }
        );

    /// <summary>
    /// Browses the theme marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> GetThemes() =>
        Task.FromResult(
            ThemeMarketplaceGone(
                "The theme marketplace is retired (UX-DEC-07-D). Governed branding is managed under /customization/branding."
            )
        );

    /// <summary>
    /// Gets featured themes (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpGet("featured")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> GetFeaturedThemes() =>
        Task.FromResult(ThemeMarketplaceGone("Featured themes are retired (UX-DEC-07-D)."));

    /// <summary>
    /// Gets theme details by slug (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpGet("{slug}")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> GetThemeBySlug(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace details are retired (UX-DEC-07-D).")
        );
    }

    /// <summary>
    /// Gets favorited themes (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpGet("favorites")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> GetFavoriteThemes() =>
        Task.FromResult(ThemeMarketplaceGone("Theme favorites are retired (UX-DEC-07-D)."));

    /// <summary>
    /// Applies a marketplace theme (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPost("{slug}/apply")]
    [PermissionRequired("tenant_settings.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> ApplyTheme(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone(
                "Applying marketplace themes is retired (UX-DEC-07-D). Use governed branding controls instead."
            )
        );
    }

    /// <summary>
    /// Toggles favorite status on a marketplace theme (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPost("{slug}/favorite")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public Task<IActionResult> ToggleFavorite(string slug)
    {
        _ = slug;
        return Task.FromResult(ThemeMarketplaceGone("Theme favorites are retired (UX-DEC-07-D)."));
    }
}
