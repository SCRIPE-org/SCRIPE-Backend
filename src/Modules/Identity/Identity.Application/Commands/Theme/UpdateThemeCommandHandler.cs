using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Update an existing theme. Partial update — only non-null fields are updated.
/// </summary>
public sealed class UpdateThemeCommandHandler : IRequestHandler<UpdateThemeCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateThemeCommandHandler"/>.
    /// </summary>
    public UpdateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Partially updates a login theme configuration with optimistic concurrency checks.
    /// </summary>
    public async Task<Result> Handle(UpdateThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        if (
            request.RowVersion is { Length: > 0 }
            && theme.RowVersion is { Length: > 0 }
            && !theme.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The theme was modified by another operation. Please refresh and retry."
            );
        }

        // Partial update — only non-null fields
        if (request.Name != null)
            theme.Name = request.Name;
        if (request.Description != null)
            theme.Description = request.Description;
        if (request.LongDescription != null)
            theme.LongDescription = request.LongDescription;
        if (request.AuthorName != null)
            theme.AuthorName = request.AuthorName;
        if (request.Version != null)
            theme.Version = request.Version;
        if (request.Category != null)
            theme.Category = request.Category;
        if (request.TargetIndustry != null)
            theme.TargetIndustry = request.TargetIndustry;
        if (request.Tags != null)
            theme.TagsJson = JsonSerializer.Serialize(request.Tags);
        if (request.PreviewImageUrl != null)
            theme.PreviewImageUrl = request.PreviewImageUrl;
        if (request.PreviewDarkImageUrl != null)
            theme.PreviewDarkImageUrl = request.PreviewDarkImageUrl;
        if (request.ThumbnailImageUrl != null)
            theme.ThumbnailImageUrl = request.ThumbnailImageUrl;
        if (request.Screenshots != null)
            theme.ScreenshotsJson = JsonSerializer.Serialize(request.Screenshots);
        if (request.AccentColor != null)
            theme.AccentColor = request.AccentColor;
        if (request.ThemeDataJson != null)
            theme.ThemeDataJson = request.ThemeDataJson;
        if (request.ThemeSchemaVersion.HasValue)
            theme.ThemeSchemaVersion = request.ThemeSchemaVersion.Value;
        if (request.IsFree.HasValue)
            theme.IsFree = request.IsFree.Value;
        if (request.PricingType != null)
        {
            if (
                !Enum.TryParse<Identity.Domain.Enums.ThemePricingType>(
                    request.PricingType,
                    true,
                    out var parsedPricing
                )
            )
                return Result.Failure(
                    Error.Validation(
                        "Theme.InvalidPricingType",
                        $"Invalid pricing type '{request.PricingType}'. Valid values: Free, EditionGated, StandaloneOnly"
                    )
                );
            theme.PricingType = parsedPricing;
        }
        if (request.MinTierLevel.HasValue)
            theme.MinTierLevel = request.MinTierLevel.Value;
        if (request.IsAlsoBuyable.HasValue)
            theme.IsAlsoBuyable = request.IsAlsoBuyable.Value;
        if (request.Price.HasValue)
            theme.Price = request.Price.Value;
        if (request.PriceCurrency != null)
            theme.PriceCurrency = request.PriceCurrency;
        if (request.DisplayOrder.HasValue)
            theme.DisplayOrder = request.DisplayOrder.Value;
        if (request.IsFeatured.HasValue)
            theme.IsFeatured = request.IsFeatured.Value;
        if (request.FeaturedUntil.HasValue)
            theme.FeaturedUntil = request.FeaturedUntil.Value;
        if (request.IsNew.HasValue)
            theme.IsNew = request.IsNew.Value;
        if (request.CompatibleLayouts != null)
            theme.CompatibleLayouts = request.CompatibleLayouts;
        if (request.HasDarkMode.HasValue)
            theme.HasDarkMode = request.HasDarkMode.Value;
        if (request.HasAccessibilityPreset.HasValue)
            theme.HasAccessibilityPreset = request.HasAccessibilityPreset.Value;
        if (request.HasContentBlocks.HasValue)
            theme.HasContentBlocks = request.HasContentBlocks.Value;
        if (request.IsSystem.HasValue)
            theme.IsSystem = request.IsSystem.Value;

        _themeRepo.Update(theme);
        theme.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The theme was modified by another operation. Please refresh and retry."
            );
        }

        return Result.Success();
    }
}
