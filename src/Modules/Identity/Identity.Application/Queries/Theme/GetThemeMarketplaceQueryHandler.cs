using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Queries.Theme;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// QUERY HANDLERS
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Get paginated marketplace themes with server-side filtering, sorting, and enrichment.
/// </summary>
public sealed class GetThemeMarketplaceQueryHandler
    : IQueryHandler<GetThemeMarketplaceQuery, PagedResult<ThemeCardDto>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly ILogger<GetThemeMarketplaceQueryHandler> _logger;

    public GetThemeMarketplaceQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        ILogger<GetThemeMarketplaceQueryHandler> logger)
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _logger = logger;
    }

    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetThemeMarketplaceQuery request,
        CancellationToken ct)
    {
        // Resolve tenant tier level via cross-module interface
        int tenantTierLevel = 0;
        bool isSystemAdmin = !_currentUser.TenantId.HasValue;
        HashSet<Guid> purchasedIds = new();

        if (_currentUser.TenantId.HasValue)
        {
            tenantTierLevel = await _featureChecker.GetTenantTierLevelAsync(_currentUser.TenantId.Value, ct);
            purchasedIds = await _themeRepo.GetPurchasedThemeIdsAsync(_currentUser.TenantId.Value, ct);
        }

        // Build filter â€” show ALL themes (no tier filter) so everyone can browse
        var filter = new ThemeMarketplaceFilter
        {
            Search = request.Search,
            Category = request.Category,
            TargetIndustry = request.TargetIndustry,
            Tags = request.Tags,
            IsFree = request.IsFree,
            HasDarkMode = request.HasDarkMode,
            HasAccessibility = request.HasAccessibility,
            IsFeatured = request.IsFeatured,
            CompatibleLayout = request.CompatibleLayout,
            SortBy = request.SortBy,
            // Don't filter by tier â€” show everything (Shopify model: browse all, gate on apply)
        };

        var (items, totalCount) = await _themeRepo.GetMarketplacePagedAsync(
            filter, request.Page, request.PageSize, ct);

        // Enrich with per-admin data
        var favoriteIds = await _themeRepo.GetFavoriteThemeIdsAsync(_currentUser.Id!.Value, ct);
        var currentThemeSlug = _currentUser.TenantId.HasValue
            ? await _themeRepo.GetCurrentThemeSlugAsync(_currentUser.TenantId.Value, ct)
            : null;
        var favoriteSet = new HashSet<Guid>(favoriteIds);

        var cards = items.Select(t => MapToCard(t, favoriteSet, currentThemeSlug, tenantTierLevel, purchasedIds, isSystemAdmin)).ToList();

        return Result.Success(new PagedResult<ThemeCardDto>(cards, totalCount, request.Page, request.PageSize));
    }

    internal ThemeCardDto MapToCard(
        LoginTheme t, HashSet<Guid> favIds, string? currentSlug,
        int tenantTierLevel, HashSet<Guid> purchasedIds, bool isSystemAdmin)
    {
        var isPurchased = purchasedIds.Contains(t.Id);
        var isIncluded = t.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated
            && tenantTierLevel >= t.MinTierLevel;
        var isAvailable = isSystemAdmin || IsThemeAvailable(t, tenantTierLevel, purchasedIds);
        var isBuyable = !isAvailable && IsThemeBuyable(t);

        return new ThemeCardDto
        {
            Id = t.Id.ToString(),
            Slug = t.Slug,
            Name = t.Name,
            Description = t.Description,
            Category = t.Category,
            TargetIndustry = t.TargetIndustry,
            ThumbnailImageUrl = t.ThumbnailImageUrl,
            AccentColor = t.AccentColor,
            Tags = DeserializeTags(t.TagsJson),
            IsFree = t.IsFree,
            PricingType = t.PricingType.ToString(),
            MinTierLevel = t.MinTierLevel,
            IsAlsoBuyable = t.IsAlsoBuyable,
            Price = t.Price,
            PriceCurrency = t.PriceCurrency,
            IsSystem = t.IsSystem,
            IsFeatured = t.IsFeatured,
            IsNew = t.IsNew,
            HasDarkMode = t.HasDarkMode,
            HasAccessibilityPreset = t.HasAccessibilityPreset,
            HasContentBlocks = t.HasContentBlocks,
            UsageCount = t.UsageCount,
            LikeCount = t.LikeCount,
            AuthorName = t.AuthorName,
            Version = t.Version,
            PublishedAt = t.PublishedAt,
            DeprecationNotice = t.DeprecationNotice,
            // Server-side enrichment
            IsFavorited = favIds.Contains(t.Id),
            IsApplied = t.Slug == currentSlug,
            IsAvailable = isAvailable,
            IsBuyable = isBuyable,
            IsPurchased = isPurchased,
            IsIncluded = isIncluded,
        };
    }

    private string[]? DeserializeTags(string? tagsJson)
    {
        if (string.IsNullOrWhiteSpace(tagsJson)) return null;
        try { return JsonSerializer.Deserialize<string[]>(tagsJson); }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid theme tags JSON payload: {TagsJson}", tagsJson);
            return null;
        }
    }

    internal static bool IsThemeAvailable(LoginTheme theme, int tenantTierLevel, HashSet<Guid> purchasedIds)
    {
        // Purchased themes are always available
        if (purchasedIds.Contains(theme.Id))
            return true;

        return theme.PricingType switch
        {
            Identity.Domain.Enums.ThemePricingType.Free => true,
            Identity.Domain.Enums.ThemePricingType.EditionGated => tenantTierLevel >= theme.MinTierLevel,
            Identity.Domain.Enums.ThemePricingType.StandaloneOnly => false, // Must purchase
            _ => false,
        };
    }

    internal static bool IsThemeBuyable(LoginTheme theme)
    {
        return theme.PricingType == Identity.Domain.Enums.ThemePricingType.StandaloneOnly
            || (theme.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated && theme.IsAlsoBuyable);
    }
}
