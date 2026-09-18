using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

public sealed class PriceSnapshotLineRepository : Repository<PriceSnapshotLine, Guid>, IPriceSnapshotLineRepository
{
    public PriceSnapshotLineRepository(CatalogPricingDbContext context) : base(context)
    {
    }

    public async Task<IReadOnlyList<PriceSnapshotLine>> GetBySnapshotIdAsync(
        Guid priceSnapshotId,
        CancellationToken ct = default) =>
        await AsNoTracking().Where(entity => entity.PriceSnapshotId == priceSnapshotId)
            .OrderBy(entity => entity.SortOrder).ToListAsync(ct);
}
