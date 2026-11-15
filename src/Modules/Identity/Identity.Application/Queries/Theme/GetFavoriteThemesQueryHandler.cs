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
/// Get admin's favorited themes.
/// </summary>
public sealed class GetFavoriteThemesQueryHandler
    : IRequestHandler<GetFavoriteThemesQuery, Result<PagedResult<ThemeCardDto>>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="GetFavoriteThemesQueryHandler"/>.
    /// </summary>
    /// <param name="themeRepo">Repository for querying login theme marketplace items.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Service for evaluating tenant feature flag enablement.</param>
    public GetFavoriteThemesQueryHandler(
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
    /// Handles <see cref="GetFavoriteThemesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetFavoriteThemesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _themeRepo.GetFavoriteThemesPagedAsync(
            _currentUser.Id!.Value,
            request.Page,
            request.PageSize,
            ct
        );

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

        var favSet = new HashSet<Guid>(items.Select(t => t.Id));
        var cards = items
            .Select(t =>
            {
                var card = GetThemeMarketplaceQueryHandler.MapToCard(
                    t,
                    favSet,
                    currentSlug,
                    tierLevel,
                    purchasedIds,
                    isSystemAdmin
                );
                return card with { IsFavorited = true }; // Override — these are favorites by definition
            })
            .ToList();

        return Result.Success(
            new PagedResult<ThemeCardDto>(cards, totalCount, request.Page, request.PageSize)
        );
    }
}
