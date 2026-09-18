using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

public interface IPriceQuoteOverrideRepository : IRepository<PriceQuoteOverride, Guid>
{
    Task<PriceQuoteOverride?> GetByQuoteIdAsync(Guid priceQuoteId, CancellationToken ct = default);
    Task<PriceQuoteOverride?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
}
