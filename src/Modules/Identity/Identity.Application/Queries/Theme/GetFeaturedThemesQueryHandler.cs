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
/// Get featured themes for the hero carousel.
/// </summary>
public sealed class GetFeaturedThemesQueryHandler
    : IRequestHandler<GetFeaturedThemesQuery, Result<IReadOnlyList<ThemeCardDto>>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetFeaturedThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<IReadOnlyList<ThemeCardDto>>> Handle(
        GetFeaturedThemesQuery request,
        CancellationToken ct
    )
    {
        var themes = await _themeRepo.GetFeaturedAsync(request.Limit, ct);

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

        var favSet = new HashSet<Guid>(favoriteIds);
        var cards =
            themes
                .Select(t =>
                    GetThemeMarketplaceQueryHandler.MapToCard(
                        t,
                        favSet,
                        currentSlug,
                        tierLevel,
                        purchasedIds,
                        isSystemAdmin
                    )
                )
                .ToList() as IReadOnlyList<ThemeCardDto>;

        return Result.Success(cards);
    }
}
