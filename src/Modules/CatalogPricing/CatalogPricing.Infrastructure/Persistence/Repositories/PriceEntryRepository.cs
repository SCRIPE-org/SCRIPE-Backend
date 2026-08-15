using Core.Infrastructure.Persistence;
using CatalogPricing.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceEntry;

/// <summary>PriceEntry repository implementation.</summary>
public class PriceEntryRepository : Repository<Entity, Guid>, IPriceEntryRepository
{
    public PriceEntryRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByPriceBookVersionIdAsync(Guid priceBookVersionId, CancellationToken ct = default) =>
        await AsNoTracking().Where(e => e.PriceBookVersionId == priceBookVersionId).ToListAsync(ct);

    public async Task<Entity?> GetByVersionAndOfferingAsync(Guid priceBookVersionId, Guid offeringId, CancellationToken ct = default) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(e => e.PriceBookVersionId == priceBookVersionId && e.OfferingId == offeringId, ct);
}
