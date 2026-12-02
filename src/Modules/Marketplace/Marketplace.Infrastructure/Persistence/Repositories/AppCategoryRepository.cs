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
    /// Retrieves a category by its URL-safe slug.
    /// Used for slug uniqueness checks during category create/update operations.
    /// </summary>
    public async Task<AppCategory?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(c => c.Slug == slug, ct);
    }

    /// <summary>
    /// Returns existing IDs from a requested category set without tracking entities.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetExistingIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken ct = default
    )
    {
        var distinctIds = ids.Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Array.Empty<Guid>();

        return await AsNoTracking()
            .Where(c => distinctIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a category by ID with a database-computed app count.
    /// Used by category detail APIs to avoid relying on unloaded navigation collections.
    /// </summary>
    public async Task<(AppCategory Category, int AppCount)?> GetByIdWithAppCountAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var result = await AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { Category = c, AppCount = c.CategoryMappings.Count })
            .FirstOrDefaultAsync(ct);

        return result is null ? null : (result.Category, result.AppCount);
    }

    /// <summary>
    /// Returns all categories with computed app counts, ordered by SortOrder.
    /// Used for the sidebar navigation and category browse page.
    /// </summary>
    public async Task<List<(AppCategory Category, int AppCount)>> GetAllWithAppCountAsync(
        CancellationToken ct = default
    )
    {
        var results = await AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new { Category = c, AppCount = c.CategoryMappings.Count })
            .ToListAsync(ct);

        return results.Select(x => (x.Category, x.AppCount)).ToList();
    }
}
