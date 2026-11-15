using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ILoginThemeRepository"/> handling theme marketplace data operations.
/// </summary>
public partial class LoginThemeRepository : ILoginThemeRepository
{
    private readonly IdentityDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginThemeRepository"/> class.
    /// </summary>
    public LoginThemeRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ─── CRUD & Validation ─────────────────────────────────

    /// <summary>
    /// Retrieves a tracked login theme by its unique identifier.
    /// </summary>
    public async Task<LoginTheme?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _dbContext.LoginThemes.FirstOrDefaultAsync(t => t.Id == id, ct);
    }

    /// <summary>
    /// Retrieves a tracked login theme by its URL slug.
    /// </summary>
    public async Task<LoginTheme?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await _dbContext.LoginThemes.FirstOrDefaultAsync(t => t.Slug == slug, ct);
    }

    /// <summary>
    /// Stages a new login theme for insertion.
    /// </summary>
    public async Task AddAsync(LoginTheme theme, CancellationToken ct = default)
    {
        await _dbContext.LoginThemes.AddAsync(theme, ct);
    }

    /// <summary>
    /// Marks an existing login theme as modified.
    /// </summary>
    public void Update(LoginTheme theme)
    {
        _dbContext.LoginThemes.Update(theme);
    }

    /// <summary>
    /// Checks whether a login theme slug already exists, optionally excluding a specific theme.
    /// </summary>
    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var query = _dbContext.LoginThemes.AsNoTracking().Where(t => t.Slug == slug);
        if (excludeId.HasValue)
            query = query.Where(t => t.Id != excludeId.Value);

        return await query.AnyAsync(ct);
    }

    // ─── Marketplace Queries ───────────────────────────────

    /// <summary>
    /// Retrieves a paginated, filtered list of active marketplace login themes.
    /// </summary>
    public async Task<(IReadOnlyList<LoginTheme> Items, int TotalCount)> GetMarketplacePagedAsync(
        ThemeMarketplaceFilter filter,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _dbContext.LoginThemes.AsNoTracking().Where(t => t.IsActive);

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
            foreach (var tag in filter.Tags)
            {
                var tagLower = tag.ToLower();
                query = query.Where(t =>
                    t.TagsJson != null && t.TagsJson.ToLower().Contains(tagLower)
                );
            }
        }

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

        query = filter.SortBy?.ToLower() switch
        {
            "newest" => query.OrderByDescending(t => t.PublishedAt ?? t.CreatedAt),
            "name" => query.OrderBy(t => t.Name),
            "usage" => query.OrderByDescending(t => t.UsageCount),
            "likes" => query.OrderByDescending(t => t.LikeCount),
            _ => query
                .OrderByDescending(t => t.UsageCount)
                .ThenByDescending(t => t.LikeCount)
                .ThenBy(t => t.DisplayOrder),
        };

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Retrieves currently featured login themes ordered by display priority.
    /// </summary>
    public async Task<IReadOnlyList<LoginTheme>> GetFeaturedAsync(
        int limit = 6,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        return await _dbContext
            .LoginThemes.AsNoTracking()
            .Where(t =>
                t.IsActive && t.IsFeatured && (t.FeaturedUntil == null || t.FeaturedUntil > now)
            )
            .OrderBy(t => t.DisplayOrder)
            .Take(limit)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves the most popular active login themes by usage and likes.
    /// </summary>
    public async Task<IReadOnlyList<LoginTheme>> GetPopularAsync(
        int limit = 10,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .LoginThemes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderByDescending(t => t.UsageCount)
            .ThenByDescending(t => t.LikeCount)
            .Take(limit)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves newly published active login themes ordered by publication date.
    /// </summary>
    public async Task<IReadOnlyList<LoginTheme>> GetNewAsync(
        int limit = 10,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .LoginThemes.AsNoTracking()
            .Where(t => t.IsActive && t.IsNew)
            .OrderByDescending(t => t.PublishedAt ?? t.CreatedAt)
            .Take(limit)
            .ToListAsync(ct);
    }
}
