using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Duplicate a theme with a new slug (for creating variants).
/// </summary>
public sealed class DuplicateThemeCommandHandler
    : IRequestHandler<DuplicateThemeCommand, Result<ThemeDetailDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of the <see cref="DuplicateThemeCommandHandler"/> class.
    /// </summary>
    public DuplicateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Handles the duplicate theme operation.
    /// </summary>
    public async Task<Result<ThemeDetailDto>> Handle(
        DuplicateThemeCommand request,
        CancellationToken ct
    )
    {
        var source = await _themeRepo.GetBySlugAsync(request.SourceSlug, ct);
        if (source == null)
            return Result.Failure<ThemeDetailDto>(
                Error.NotFound("Theme.NotFound", $"Source theme '{request.SourceSlug}' not found")
            );

        if (await _themeRepo.SlugExistsAsync(request.NewSlug, ct: ct))
            return Result.Failure<ThemeDetailDto>(
                Error.Conflict(
                    "Theme.SlugExists",
                    $"A theme with slug '{request.NewSlug}' already exists"
                )
            );

        var duplicate = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = request.NewName,
            Slug = request.NewSlug.ToLower().Trim(),
            Description = source.Description,
            LongDescription = source.LongDescription,
            AuthorName = source.AuthorName,
            Version = "1.0.0",
            Category = source.Category,
            TargetIndustry = source.TargetIndustry,
            TagsJson = source.TagsJson,
            PreviewImageUrl = source.PreviewImageUrl,
            PreviewDarkImageUrl = source.PreviewDarkImageUrl,
            ThumbnailImageUrl = source.ThumbnailImageUrl,
            ScreenshotsJson = source.ScreenshotsJson,
            AccentColor = source.AccentColor,
            ThemeDataJson = source.ThemeDataJson,
            ThemeSchemaVersion = source.ThemeSchemaVersion,
            IsFree = source.IsFree,
            PricingType = source.PricingType,
            MinTierLevel = source.MinTierLevel,
            IsAlsoBuyable = source.IsAlsoBuyable,
            Price = source.Price,
            PriceCurrency = source.PriceCurrency,
            DisplayOrder = source.DisplayOrder + 1,
            CompatibleLayouts = source.CompatibleLayouts,
            HasDarkMode = source.HasDarkMode,
            HasAccessibilityPreset = source.HasAccessibilityPreset,
            HasContentBlocks = source.HasContentBlocks,
            IsSystem = false, // Duplicates are never system themes
            IsActive = true,
            PublishedAt = DateTime.UtcNow,
        };

        await _themeRepo.AddAsync(duplicate, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new ThemeDetailDto
            {
                Id = duplicate.Id.ToString(),
                Slug = duplicate.Slug,
                Name = duplicate.Name,
                Description = duplicate.Description,
                LongDescription = duplicate.LongDescription,
                Category = duplicate.Category,
                ThemeDataJson = duplicate.ThemeDataJson,
                ThemeSchemaVersion = duplicate.ThemeSchemaVersion,
                IsFree = duplicate.IsFree,
                PricingType = duplicate.PricingType.ToString(),
                MinTierLevel = duplicate.MinTierLevel,
                IsAlsoBuyable = duplicate.IsAlsoBuyable,
                Price = duplicate.Price,
                PriceCurrency = duplicate.PriceCurrency,
                IsSystem = false,
                HasDarkMode = duplicate.HasDarkMode,
                HasAccessibilityPreset = duplicate.HasAccessibilityPreset,
                HasContentBlocks = duplicate.HasContentBlocks,
                PublishedAt = duplicate.PublishedAt,
                AuthorName = duplicate.AuthorName,
                Version = duplicate.Version,
                CompatibleLayouts = duplicate.CompatibleLayouts,
                DisplayOrder = duplicate.DisplayOrder,
                IsFavorited = false,
                IsApplied = false,
                IsAvailable = true,
            }
        );
    }
}
