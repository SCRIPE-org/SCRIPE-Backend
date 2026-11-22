using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.Offering;

/// <summary>Offering repository implementation.</summary>
/// <summary>
/// Represents the OfferingRepository type.
/// </summary>
public class OfferingRepository : Repository<Entity, Guid>, IOfferingRepository
{
    public OfferingRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByCatalogItemIdAsync(
        Guid catalogItemId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.CatalogItemId == catalogItemId).ToListAsync(ct);
}
