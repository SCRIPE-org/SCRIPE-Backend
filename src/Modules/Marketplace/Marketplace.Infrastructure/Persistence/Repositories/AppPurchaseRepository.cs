using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppPurchase"/> entities.
/// Supports duplicate-purchase detection and paginated retrieval with optional tenant scoping.
/// </summary>
public class AppPurchaseRepository : Repository<AppPurchase, Guid>, IAppPurchaseRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppPurchaseRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Checks whether a tenant has already purchased the given listing.
    /// Used to enforce the one-purchase-per-tenant-per-app rule.
    /// </summary>
    public async Task<AppPurchase?> GetByTenantAndListingAsync(
        Guid tenantId,
        Guid appListingId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.AppListingId == appListingId, ct);
    }

    /// <summary>
    /// Returns a paginated list of purchases with optional tenant filter.
    /// Sorted by purchase date descending. Eager-loads the associated listing.
    /// </summary>
    public async Task<(List<AppPurchase> Items, int Total)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Include(p => p.AppListing).AsQueryable();

        if (tenantId.HasValue)
            query = query.Where(p => p.TenantId == tenantId.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PurchaseDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }
}
