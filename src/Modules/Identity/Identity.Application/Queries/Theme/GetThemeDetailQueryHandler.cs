using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;

/// <summary>
/// Get full theme detail by slug for preview modal.
/// </summary>
public sealed class GetThemeDetailQueryHandler
    : IRequestHandler<GetThemeDetailQuery, Result<ThemeDetailDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetThemeDetailQueryHandler"/>.
    /// </summary>
    /// <param name="themeRepo">Repository for querying login theme marketplace items.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
    public GetThemeDetailQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Handles <see cref="GetThemeDetailQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<ThemeDetailDto>> Handle(
        GetThemeDetailQuery request,
        CancellationToken ct
    )
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure<ThemeDetailDto>(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;

        int tierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tierLevel = await _featureChecker.GetTenantTierLevelAsync(
                _currentUser.TenantId.Value,
                ct
            );
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(
                _currentUser.TenantId.Value,
                ct
            );
        }

        var isPurchased = purchasedIds.Contains(theme.Id);
        var isIncluded =
            theme.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated
            && tierLevel >= theme.MinTierLevel;
        var isAvailable =
            isSystemAdmin
            || GetThemeMarketplaceQueryHandler.IsThemeAvailable(theme, tierLevel, purchasedIds);
        var isBuyable = !isAvailable && GetThemeMarketplaceQueryHandler.IsThemeBuyable(theme);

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
                Tags = string.IsNullOrWhiteSpace(theme.TagsJson)
                    ? null
                    : JsonSerializer.Deserialize<string[]>(theme.TagsJson),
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
                UsageCount = theme.UsageCount,
                LikeCount = theme.LikeCount,
                AuthorName = theme.AuthorName,
                Version = theme.Version,
                PublishedAt = theme.PublishedAt,
                DeprecationNotice = theme.DeprecationNotice,
                IsFavorited = favoriteIds.Contains(theme.Id),
                IsApplied = theme.Slug == currentSlug,
                IsAvailable = isAvailable,
                IsBuyable = isBuyable,
                IsPurchased = isPurchased,
                IsIncluded = isIncluded,
                // Detail-only fields
                PreviewImageUrl = theme.PreviewImageUrl,
                PreviewDarkImageUrl = theme.PreviewDarkImageUrl,
                Screenshots = string.IsNullOrWhiteSpace(theme.ScreenshotsJson)
                    ? null
                    : JsonSerializer.Deserialize<string[]>(theme.ScreenshotsJson),
                CompatibleLayouts = theme.CompatibleLayouts,
                ThemeDataJson = theme.ThemeDataJson,
                ThemeSchemaVersion = theme.ThemeSchemaVersion,
                ReplacedBySlug = theme.ReplacedBySlug,
                DisplayOrder = theme.DisplayOrder,
            }
        );
    }
}
