using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Theme;
using global::Identity.Application.DTOs.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="ThemesController"/> covering theme creation, updates, deletion, and purchase recording.
/// </summary>
public sealed partial class ThemesController
{
    // ═══════════════════════════════════════════════════════════════
    //  THEME MANAGEMENT (system admin only)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Creates a new theme in the marketplace (system admin only).
    /// </summary>
    /// <param name="request">The theme creation payload.</param>
    /// <returns>The created theme detail payload.</returns>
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

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetThemeBySlug),
            value => new { slug = value.Slug }
        );
    }

    /// <summary>
    /// Updates an existing theme by slug (partial update; system admin only).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <param name="request">The partial theme update payload.</param>
    /// <returns>No content when the theme is updated.</returns>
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
    /// Soft-deletes a non-system theme by setting IsActive to false (system admin only).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <returns>No content when the theme is deleted.</returns>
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
    /// Marks a theme as deprecated with a notice and optional replacement slug (system admin only).
    /// </summary>
    /// <param name="slug">The unique theme slug.</param>
    /// <param name="request">The deprecation notice and replacement details.</param>
    /// <returns>No content when deprecation succeeds.</returns>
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
    /// Duplicates an existing theme under a new slug and display name (system admin only).
    /// </summary>
    /// <param name="slug">The source theme slug.</param>
    /// <param name="request">The target slug and display name payload.</param>
    /// <returns>The duplicated theme detail payload.</returns>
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

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetThemeBySlug),
            value => new { slug = value.Slug }
        );
    }

    /// <summary>
    /// Bulk-updates theme display ordering in the marketplace gallery (system admin only).
    /// </summary>
    /// <param name="request">The mapping of theme slugs to display order positions.</param>
    /// <returns>No content when reordering succeeds.</returns>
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
