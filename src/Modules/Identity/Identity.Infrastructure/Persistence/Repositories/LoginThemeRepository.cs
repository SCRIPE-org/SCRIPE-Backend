using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of ILoginThemeRepository.
/// Handles all theme marketplace data operations.
/// Business logic (edition validation, merge strategy, etc.) stays in command handlers.
/// </summary>
public class LoginThemeRepository : ILoginThemeRepository
{
    private readonly IdentityDbContext _dbContext;

    public LoginThemeRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ─── CRUD ──────────────────────────────────────────────

    public async Task<LoginTheme?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext.LoginThemes.FirstOrDefaultAsync(t => t.Id == id, ct);
    }

    public async Task<LoginTheme?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await _dbContext.LoginThemes.FirstOrDefaultAsync(t => t.Slug == slug, ct);
    }

    public async Task AddAsync(LoginTheme theme, CancellationToken ct = default)
    {
        await _dbContext.LoginThemes.AddAsync(theme, ct);
    }

    public void Update(LoginTheme theme)
    {
        _dbContext.LoginThemes.Update(theme);
    }

    // ─── Marketplace Queries ───────────────────────────────

    public async Task<(IReadOnlyList<LoginTheme> Items, int TotalCount)> GetMarketplacePagedAsync(
        ThemeMarketplaceFilter filter,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _dbContext.LoginThemes.Where(t => t.IsActive).AsQueryable();

        // ── Apply filters ──
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.ToLower();
            query = query.Where(t =>
                t.Name.ToLower().Contains(search)
                || (t.Description != null && t.Description.ToLower().Contains(search))
                || (t.TagsJson != null && t.TagsJson.ToLower().Contains(search))
            );
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(t => t.Category == filter.Category);

        if (!string.IsNullOrWhiteSpace(filter.TargetIndustry))
            query = query.Where(t => t.TargetIndustry == filter.TargetIndustry);

        if (filter.IsFree.HasValue)
            query = query.Where(t => t.IsFree == filter.IsFree.Value);

        if (filter.HasDarkMode.HasValue)
            query = query.Where(t => t.HasDarkMode == filter.HasDarkMode.Value);

        if (filter.HasAccessibility.HasValue)
            query = query.Where(t => t.HasAccessibilityPreset == filter.HasAccessibility.Value);

        if (filter.IsFeatured.HasValue)
            query = query.Where(t => t.IsFeatured == filter.IsFeatured.Value);

        if (!string.IsNullOrWhiteSpace(filter.CompatibleLayout))
        {
            var layout = filter.CompatibleLayout;
            query = query.Where(t =>
                t.CompatibleLayouts == "*"
                || (t.CompatibleLayouts != null && t.CompatibleLayouts.Contains(layout))
            );
        }

        if (filter.Tags is { Length: > 0 })
        {
            // Theme must match at least one tag
            foreach (var tag in filter.Tags)
            {
                var tagLower = tag.ToLower();
                query = query.Where(t =>
                    t.TagsJson != null && t.TagsJson.ToLower().Contains(tagLower)
                );
            }
        }

        // Tier-level filter: themes available for this tenant's edition tier
        if (filter.TenantTierLevel.HasValue)
        {
            var tier = filter.TenantTierLevel.Value;
            query = query.Where(t =>
                t.PricingType == Identity.Domain.Enums.ThemePricingType.Free
                || (
                    t.PricingType == Identity.Domain.Enums.ThemePricingType.EditionGated
                    && t.MinTierLevel <= tier
                )
            );
        }

        // ── Apply sorting ──
        query = filter.SortBy?.ToLower() switch
        {
            "newest" => query.OrderByDescending(t => t.PublishedAt ?? t.CreatedAt),
            "name" => query.OrderBy(t => t.Name),
            "usage" => query.OrderByDescending(t => t.UsageCount),
            "likes" => query.OrderByDescending(t => t.LikeCount),
            _ => query
                .OrderByDescending(t => t.UsageCount)
                .ThenByDescending(t => t.LikeCount)
                .ThenBy(t => t.DisplayOrder), // "popular" default
        };

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<LoginTheme>> GetFeaturedAsync(
        int limit = 6,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return await _dbContext
            .LoginThemes.Where(t =>
                t.IsActive && t.IsFeatured && (t.FeaturedUntil == null || t.FeaturedUntil > now)
            )
            .OrderBy(t => t.DisplayOrder)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LoginTheme>> GetPopularAsync(
        int limit = 10,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .LoginThemes.Where(t => t.IsActive)
            .OrderByDescending(t => t.UsageCount)
            .ThenByDescending(t => t.LikeCount)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LoginTheme>> GetNewAsync(
        int limit = 10,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .LoginThemes.Where(t => t.IsActive && t.IsNew)
            .OrderByDescending(t => t.PublishedAt ?? t.CreatedAt)
            .Take(limit)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    // ─── Favorites ─────────────────────────────────────────

    public async Task<bool> IsFavoritedAsync(
        Guid adminId,
        Guid themeId,
        CancellationToken ct = default
    )
    {
        return await _dbContext.TenantThemeFavorites.AnyAsync(
            f => f.AdminId == adminId && f.LoginThemeId == themeId,
            ct
        );
    }

    public async Task AddFavoriteAsync(TenantThemeFavorite favorite, CancellationToken ct = default)
    {
        await _dbContext.TenantThemeFavorites.AddAsync(favorite, ct);
    }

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
            .TenantThemeFavorites.Where(f => f.AdminId == adminId)
            .Join(
                _dbContext.LoginThemes.Where(t => t.IsActive),
                f => f.LoginThemeId,
                t => t.Id,
                (f, t) => t
            )
            .OrderByDescending(t => t.LikeCount);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking()
            .ToListAsync(ct);

        return (items, totalCount);
    }

    // ─── Apply Log ─────────────────────────────────────────

    public async Task AddApplyLogAsync(ThemeApplyLog log, CancellationToken ct = default)
    {
        await _dbContext.ThemeApplyLogs.AddAsync(log, ct);
    }

    public async Task<string?> GetCurrentThemeSlugAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .ThemeApplyLogs.Where(l => l.TenantId == tenantId)
            .OrderByDescending(l => l.AppliedAt)
            .Select(l => l.ThemeSlug)
            .FirstOrDefaultAsync(ct);
    }

    // ─── Validation ────────────────────────────────────────

    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = _dbContext.LoginThemes.Where(t => t.Slug == slug);
        if (excludeId.HasValue)
            query = query.Where(t => t.Id != excludeId.Value);

        return await query.AnyAsync(ct);
    }

    // ─── Purchases ─────────────────────────────────────────

    public async Task<HashSet<Guid>> GetPurchasedThemeIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var ids = await _dbContext
            .LoginThemePurchases.Where(p => p.TenantId == tenantId && !p.IsRefunded && !p.IsDeleted)
            .Select(p => p.LoginThemeId)
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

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

    public async Task AddPurchaseAsync(LoginThemePurchase purchase, CancellationToken ct = default)
    {
        await _dbContext.LoginThemePurchases.AddAsync(purchase, ct);
    }
}
