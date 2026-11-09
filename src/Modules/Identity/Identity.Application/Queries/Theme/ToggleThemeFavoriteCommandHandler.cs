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
/// Toggle favorite on a theme. Atomically updates LikeCount.
/// </summary>
public sealed class ToggleThemeFavoriteCommandHandler
    : IRequestHandler<ToggleThemeFavoriteCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ToggleThemeFavoriteCommandHandler(
        ILoginThemeRepository themeRepo,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ToggleThemeFavoriteCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null || !theme.IsActive)
            return Result.Failure(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        var isFavorited = await _themeRepo.IsFavoritedAsync(_currentUser.Id!.Value, theme.Id, ct);

        if (isFavorited)
        {
            // Remove favorite + decrement LikeCount
            await _themeRepo.RemoveFavoriteAsync(_currentUser.Id!.Value, theme.Id, ct);
            theme.LikeCount = Math.Max(0, theme.LikeCount - 1);
        }
        else
        {
            // Add favorite + increment LikeCount
            var favorite = new TenantThemeFavorite
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId ?? Guid.Empty,
                AdminId = _currentUser.Id!.Value,
                LoginThemeId = theme.Id,
                FavoritedAt = DateTime.UtcNow,
            };
            await _themeRepo.AddFavoriteAsync(favorite, ct);
            theme.LikeCount++;
        }

        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
