using Core.Infrastructure.Persistence;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="AppPricing"/> entities.
/// Provides listing-scoped lookup for the one-to-one pricing relationship.
/// </summary>
public class AppPricingRepository : Repository<AppPricing, Guid>, IAppPricingRepository
{
    /// <summary>Initializes the repository with the Marketplace database context.</summary>
    public AppPricingRepository(MarketplaceDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves the pricing record for the specified app listing.
    /// Returns null if the listing uses the default free pricing (no pricing row).
    /// </summary>
    public async Task<AppPricing?> GetByListingIdAsync(
        Guid appListingId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().FirstOrDefaultAsync(p => p.AppListingId == appListingId, ct);
    }
}
