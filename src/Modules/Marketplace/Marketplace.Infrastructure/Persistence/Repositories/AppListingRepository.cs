using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppListing"/> entities.
/// Provides full-detail eager loading, paginated search with multi-filter support,
/// featured listing retrieval, and category mapping management.
/// </summary>
public class AppListingRepository : Repository<AppListing, Guid>, IAppListingRepository
{
    private readonly MarketplaceDbContext _dbContext;

    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppListingRepository(MarketplaceDbContext context)
        : base(context)
    {
        _dbContext = context;
    }

    /// <summary>
    /// Loads a single listing with all related entities (developer, pricing, screenshots, categories).
    /// Uses AsNoTracking for read-only performance.
    /// </summary>
    public async Task<AppListing?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(l => l.DeveloperProfile)
            .Include(l => l.Pricing)
            .Include(l => l.Screenshots.OrderBy(s => s.SortOrder))
            .Include(l => l.CategoryMappings)
                .ThenInclude(cm => cm.AppCategory)
            .FirstOrDefaultAsync(l => l.Id == id, ct);
    }

    /// <summary>
    /// Returns a paginated list of listings with optional text search, category, publication,
    /// and pricing-model filters. Sorted by the requested key, defaulting to featured then
    /// creation date descending.
    /// </summary>
    public async Task<(List<AppListing> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? categoryId,
        bool? publishedOnly,
        PricingModel? pricingModel,
        string? sortBy,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Include(l => l.DeveloperProfile)
            .Include(l => l.Pricing)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(l =>
                l.Name.Contains(search)
                || l.Tagline.Contains(search)
                || l.Description.Contains(search)
            );

        if (categoryId.HasValue)
            query = query.Where(l =>
                l.CategoryMappings.Any(cm => cm.AppCategoryId == categoryId.Value)
            );

        if (publishedOnly == true)
            query = query.Where(l => l.IsPublished);

        if (pricingModel.HasValue)
            query = query.Where(l => l.Pricing != null && l.Pricing.Model == pricingModel.Value);

        var total = await query.CountAsync(ct);

        query = sortBy switch
        {
            "popular" => query.OrderByDescending(l => l.TotalInstalls),
            "rating" => query.OrderByDescending(l => l.AverageRating),
            "price" => query.OrderBy(l => l.Pricing != null ? l.Pricing.Price : 0m),
            _ => query.OrderByDescending(l => l.IsFeatured).ThenByDescending(l => l.CreatedAt),
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, total);
    }

    /// <summary>
    /// Returns published and featured listings ordered by average rating, limited to the requested count.
    /// Used for the storefront hero section.
    /// </summary>
    public async Task<List<AppListing>> GetFeaturedAsync(int limit, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(l => l.DeveloperProfile)
            .Include(l => l.Pricing)
            .Where(l => l.IsPublished && l.IsFeatured)
            .OrderByDescending(l => l.AverageRating)
            .Take(limit)
            .ToListAsync(ct);
    }

    /// <summary>Adds a new category-to-listing mapping to the change tracker.</summary>
    public async Task AddCategoryMappingAsync(
        AppCategoryMapping mapping,
        CancellationToken ct = default
    )
    {
        await _dbContext.Set<AppCategoryMapping>().AddAsync(mapping, ct);
    }
}
