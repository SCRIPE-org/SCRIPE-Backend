using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppCategory"/> entities.
/// Provides slug-based lookup and aggregate app count retrieval for storefront navigation.
/// </summary>
public class AppCategoryRepository : Repository<AppCategory, Guid>, IAppCategoryRepository
{
    private readonly MarketplaceDbContext _dbContext;

    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppCategoryRepository(MarketplaceDbContext context)
        : base(context)
    {
        _dbContext = context;
    }

    /// <summary>
    /// Retrieves a category by its URL-safe slug with eager-loaded category mappings.
    /// Used for slug-based routing on the storefront browse page.
    /// </summary>
    public async Task<AppCategory?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(c => c.CategoryMappings)
            .FirstOrDefaultAsync(c => c.Slug == slug, ct);
    }

    /// <summary>
    /// Returns all categories with computed app counts, ordered by SortOrder.
    /// Used for the sidebar navigation and category browse page.
    /// </summary>
    public async Task<List<(AppCategory Category, int AppCount)>> GetAllWithAppCountAsync(CancellationToken ct = default)
    {
        var results = await AsNoTracking()
            .Include(c => c.CategoryMappings)
            .OrderBy(c => c.SortOrder)
            .Select(c => new { Category = c, AppCount = c.CategoryMappings.Count })
            .ToListAsync(ct);

        return results.Select(x => (x.Category, x.AppCount)).ToList();
    }
}
