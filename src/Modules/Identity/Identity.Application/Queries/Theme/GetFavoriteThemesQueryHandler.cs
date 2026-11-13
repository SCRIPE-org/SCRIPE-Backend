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
public sealed class GetMyFavoriteThemesQueryHandler
    : IRequestHandler<GetMyFavoriteThemesQuery, Result<PagedResult<ThemeCardDto>>>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public GetMyFavoriteThemesQueryHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker
    )
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<PagedResult<ThemeCardDto>>> Handle(
        GetMyFavoriteThemesQuery request,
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
