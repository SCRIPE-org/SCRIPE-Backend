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

    /// <summary>
    /// Initializes a new instance of <see cref="GetFeaturedThemesQueryHandler"/>.
    /// </summary>
    /// <param name="themeRepo">Repository for querying login theme marketplace items.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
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

    /// <summary>
    /// Handles <see cref="GetFeaturedThemesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
