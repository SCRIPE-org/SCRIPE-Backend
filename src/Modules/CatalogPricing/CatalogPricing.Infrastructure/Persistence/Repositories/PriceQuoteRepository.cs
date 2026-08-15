using Core.Infrastructure.Persistence;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceQuote;

/// <summary>PriceQuote repository implementation.</summary>
public class PriceQuoteRepository : Repository<Entity, Guid>, IPriceQuoteRepository
{
    public PriceQuoteRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<bool> QuoteNumberExistsAsync(string quoteNumber, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.QuoteNumber == quoteNumber, ct);

    public async Task<IReadOnlyList<Entity>> GetExpiredActiveQuotesAsync(DateTime asOfUtc, CancellationToken ct = default) =>
        await AsNoTracking()
            .Where(e => e.Status == PriceQuoteStatus.Active && e.ExpiresAtUtc <= asOfUtc)
            .ToListAsync(ct);
}
