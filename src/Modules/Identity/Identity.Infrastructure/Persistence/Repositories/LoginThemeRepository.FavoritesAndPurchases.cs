using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Favorite toggles, apply audit logging, and theme purchase persistence for <see cref="LoginThemeRepository"/>.
/// </summary>
public partial class LoginThemeRepository
{
    // ─── Favorites ─────────────────────────────────────────

    /// <summary>
    /// Determines whether an administrator has favorited a specific login theme.
    /// </summary>
    public async Task<bool> IsFavoritedAsync(
        Guid adminId,
        Guid themeId,
        CancellationToken ct = default
    )
    {
        return await _dbContext.TenantThemeFavorites.AsNoTracking().AnyAsync(
            f => f.AdminId == adminId && f.LoginThemeId == themeId,
            ct
        );
    }

    /// <summary>
    /// Stages a theme favorite record for insertion.
    /// </summary>
    public async Task AddFavoriteAsync(TenantThemeFavorite favorite, CancellationToken ct = default)
    {
        await _dbContext.TenantThemeFavorites.AddAsync(favorite, ct);
    }

    /// <summary>
    /// Removes a theme favorite record if it exists for the specified administrator.
    /// </summary>
    public async Task RemoveFavoriteAsync(
        Guid adminId,
        Guid themeId,
        CancellationToken ct = default
    )
    {
        var favorite = await _dbContext.TenantThemeFavorites.FirstOrDefaultAsync(
            f => f.AdminId == adminId && f.LoginThemeId == themeId,
            ct
        );

        if (favorite != null)
            _dbContext.TenantThemeFavorites.Remove(favorite);
    }

    /// <summary>
    /// Retrieves the identifiers of all themes favorited by an administrator.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetFavoriteThemeIdsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .TenantThemeFavorites.Where(f => f.AdminId == adminId)
            .AsNoTracking()
            .Select(f => f.LoginThemeId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a paginated list of active themes favorited by an administrator.
    /// </summary>
    public async Task<(
        IReadOnlyList<LoginTheme> Items,
        int TotalCount
    )> GetFavoriteThemesPagedAsync(
        Guid adminId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _dbContext
            .TenantThemeFavorites.AsNoTracking()
            .Where(f => f.AdminId == adminId)
            .Join(
                _dbContext.LoginThemes.AsNoTracking().Where(t => t.IsActive),
                f => f.LoginThemeId,
                t => t.Id,
                (f, t) => t
            )
            .OrderByDescending(t => t.LikeCount);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    // ─── Apply Log ─────────────────────────────────────────

    /// <summary>
    /// Stages a theme application audit log entry.
    /// </summary>
    public async Task AddApplyLogAsync(ThemeApplyLog log, CancellationToken ct = default)
    {
        await _dbContext.ThemeApplyLogs.AddAsync(log, ct);
    }

    /// <summary>
    /// Retrieves the most recently applied theme slug for a tenant.
    /// </summary>
    public async Task<string?> GetCurrentThemeSlugAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .ThemeApplyLogs.AsNoTracking()
            .Where(l => l.TenantId == tenantId)
            .OrderByDescending(l => l.AppliedAt)
            .Select(l => l.ThemeSlug)
            .FirstOrDefaultAsync(ct);
    }

    // ─── Purchases ─────────────────────────────────────────

    /// <summary>
    /// Retrieves the distinct set of active purchased login theme identifiers for a tenant.
    /// </summary>
    public async Task<HashSet<Guid>> GetPurchasedThemeIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var ids = await _dbContext
            .LoginThemePurchases.AsNoTracking()
            .Where(p => p.TenantId == tenantId && !p.IsRefunded && !p.IsDeleted)
            .Select(p => p.LoginThemeId)
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

    /// <summary>
    /// Retrieves an active purchase record for a tenant and theme.
    /// </summary>
    public async Task<LoginThemePurchase?> GetPurchaseAsync(
        Guid tenantId,
        Guid themeId,
        CancellationToken ct = default
    )
    {
        return await _dbContext.LoginThemePurchases.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.LoginThemeId == themeId && !p.IsRefunded,
            ct
        );
    }

    /// <summary>
    /// Stages a new login theme purchase record for insertion.
    /// </summary>
    public async Task AddPurchaseAsync(LoginThemePurchase purchase, CancellationToken ct = default)
    {
        await _dbContext.LoginThemePurchases.AddAsync(purchase, ct);
    }
}
