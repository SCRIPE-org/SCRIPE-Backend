using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceQuoteLine;

/// <summary>PriceQuoteLine repository implementation.</summary>
/// <summary>
/// Represents the PriceQuoteLineRepository type.
/// </summary>
public class PriceQuoteLineRepository : Repository<Entity, Guid>, IPriceQuoteLineRepository
{
    public PriceQuoteLineRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByQuoteIdAsync(
        Guid priceQuoteId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PriceQuoteId == priceQuoteId)
            .OrderBy(e => e.SortOrder)
            .ToListAsync(ct);
}
