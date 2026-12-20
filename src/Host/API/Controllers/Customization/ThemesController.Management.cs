using Core.Application.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="ThemesController"/> returning deterministic HTTP 410 Gone
/// responses for retired theme marketplace management endpoints (SCRIPE-832 / UX-DEC-07-D).
/// </summary>
public sealed partial class ThemesController
{
    /// <summary>
    /// Creates a theme in the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPost]
    [PermissionRequired("themes.create")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> CreateTheme() =>
        Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace creation is retired (UX-DEC-07-D).")
        );

    /// <summary>
    /// Updates a theme in the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPut("{slug}")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> UpdateTheme(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace updates are retired (UX-DEC-07-D).")
        );
    }

    /// <summary>
    /// Deletes a theme from the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpDelete("{slug}")]
    [PermissionRequired("themes.delete")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> DeleteTheme(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace deletion is retired (UX-DEC-07-D).")
        );
    }

    /// <summary>
    /// Deprecates a theme in the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPost("{slug}/deprecate")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> DeprecateTheme(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace deprecation is retired (UX-DEC-07-D).")
        );
    }

    /// <summary>
    /// Duplicates a theme in the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <param name="slug">The source theme slug.</param>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPost("{slug}/duplicate")]
    [PermissionRequired("themes.create")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> DuplicateTheme(string slug)
    {
        _ = slug;
        return Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace duplication is retired (UX-DEC-07-D).")
        );
    }

    /// <summary>
    /// Reorders themes in the marketplace (retired under UX-DEC-07-D / SCRIPE-832).
    /// </summary>
    /// <returns>HTTP 410 Gone because the theme marketplace is retired.</returns>
    [HttpPut("reorder")]
    [PermissionRequired("themes.update")]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> ReorderThemes() =>
        Task.FromResult(
            ThemeMarketplaceGone("Theme marketplace reordering is retired (UX-DEC-07-D).")
        );
}
