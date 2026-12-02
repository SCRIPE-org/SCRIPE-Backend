using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// COMMAND HANDLERS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Create a new theme in the marketplace.
/// All business rules enforced server-side.
/// </summary>
public sealed partial class CreateThemeCommandHandler
    : IRequestHandler<CreateThemeCommand, Result<ThemeDetailDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateThemeCommandHandler"/> class.
    /// </summary>
    public CreateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Handles the create theme operation.
    /// </summary>
    public async Task<Result<ThemeDetailDto>> Handle(
        CreateThemeCommand request,
        CancellationToken ct
    )
    {
        // Server-side validation: slug uniqueness
        if (await _themeRepo.SlugExistsAsync(request.Slug, ct: ct))
            return Result.Failure<ThemeDetailDto>(
                Error.Conflict(
                    "Theme.SlugExists",
                    $"A theme with slug '{request.Slug}' already exists"
                )
            );

        // Server-side validation: slug format
        if (!IsValidSlug(request.Slug))
            return Result.Failure<ThemeDetailDto>(
                Error.Validation(
                    "Theme.InvalidSlug",
                    "Slug must be lowercase, alphanumeric with hyphens only"
                )
            );

        // Server-side validation: pricing type enum
        if (
            !Enum.TryParse<Identity.Domain.Enums.ThemePricingType>(
                request.PricingType,
                true,
                out var pricingType
            )
        )
            return Result.Failure<ThemeDetailDto>(
                Error.Validation(
                    "Theme.InvalidPricingType",
                    $"Invalid pricing type '{request.PricingType}'. Valid values: Free, EditionGated, StandaloneOnly"
                )
            );

        var theme = new LoginTheme
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Slug = request.Slug.ToLowerInvariant().Trim(),
            Description = request.Description,
            LongDescription = request.LongDescription,
            AuthorName = request.AuthorName,
            Version = request.Version ?? "1.0.0",
            Category = request.Category,
            TargetIndustry = request.TargetIndustry,
            TagsJson = request.Tags != null ? JsonSerializer.Serialize(request.Tags) : null,
            PreviewImageUrl = request.PreviewImageUrl,
            PreviewDarkImageUrl = request.PreviewDarkImageUrl,
            ThumbnailImageUrl = request.ThumbnailImageUrl,
            ScreenshotsJson =
                request.Screenshots != null ? JsonSerializer.Serialize(request.Screenshots) : null,
            AccentColor = request.AccentColor,
            ThemeDataJson = request.ThemeDataJson,
            ThemeSchemaVersion = request.ThemeSchemaVersion,
            IsFree = request.IsFree,
            PricingType = pricingType,
            MinTierLevel = request.MinTierLevel,
            IsAlsoBuyable = request.IsAlsoBuyable,
            Price = request.Price,
            PriceCurrency = request.PriceCurrency,
            DisplayOrder = request.DisplayOrder,
            IsFeatured = request.IsFeatured,
            FeaturedUntil = request.FeaturedUntil,
            IsNew = request.IsNew,
            CompatibleLayouts = request.CompatibleLayouts,
            HasDarkMode = request.HasDarkMode,
            HasAccessibilityPreset = request.HasAccessibilityPreset,
            HasContentBlocks = request.HasContentBlocks,
            IsSystem = request.IsSystem,
            IsActive = true,
            PublishedAt = DateTime.UtcNow,
        };

        await _themeRepo.AddAsync(theme, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new ThemeDetailDto
            {
                Id = theme.Id.ToString(),
                Slug = theme.Slug,
                Name = theme.Name,
                Description = theme.Description,
                LongDescription = theme.LongDescription,
                Category = theme.Category,
                TargetIndustry = theme.TargetIndustry,
                ThumbnailImageUrl = theme.ThumbnailImageUrl,
                AccentColor = theme.AccentColor,
                Tags = request.Tags,
                IsFree = theme.IsFree,
                PricingType = theme.PricingType.ToString(),
                MinTierLevel = theme.MinTierLevel,
                IsAlsoBuyable = theme.IsAlsoBuyable,
                Price = theme.Price,
                PriceCurrency = theme.PriceCurrency,
                IsSystem = theme.IsSystem,
                IsFeatured = theme.IsFeatured,
                IsNew = theme.IsNew,
                HasDarkMode = theme.HasDarkMode,
                HasAccessibilityPreset = theme.HasAccessibilityPreset,
                HasContentBlocks = theme.HasContentBlocks,
                UsageCount = 0,
                LikeCount = 0,
                AuthorName = theme.AuthorName,
                Version = theme.Version,
                PublishedAt = theme.PublishedAt,
                PreviewImageUrl = theme.PreviewImageUrl,
                PreviewDarkImageUrl = theme.PreviewDarkImageUrl,
                Screenshots = request.Screenshots,
                CompatibleLayouts = theme.CompatibleLayouts,
                ThemeDataJson = theme.ThemeDataJson,
                ThemeSchemaVersion = theme.ThemeSchemaVersion,
                DisplayOrder = theme.DisplayOrder,
                IsFavorited = false,
                IsApplied = false,
                IsAvailable = true,
            }
        );
    }

    private static bool IsValidSlug(string slug) => MyRegex().IsMatch(slug);

    [System.Text.RegularExpressions.GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial System.Text.RegularExpressions.Regex MyRegex();
}
