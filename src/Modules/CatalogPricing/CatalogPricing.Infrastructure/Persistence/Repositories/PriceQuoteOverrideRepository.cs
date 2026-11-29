using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the PriceQuoteOverrideRepository type.
/// </summary>
public sealed class PriceQuoteOverrideRepository(CatalogPricingDbContext context)
    : Repository<PriceQuoteOverride, Guid>(context),
        IPriceQuoteOverrideRepository
{
    public Task<PriceQuoteOverride?> GetByQuoteIdAsync(
        Guid priceQuoteId,
        CancellationToken ct = default
    ) => AsQueryable().FirstOrDefaultAsync(item => item.PriceQuoteId == priceQuoteId, ct);

    public Task<PriceQuoteOverride?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) => AsQueryable().FirstOrDefaultAsync(item => item.IdempotencyKey == idempotencyKey, ct);
}
