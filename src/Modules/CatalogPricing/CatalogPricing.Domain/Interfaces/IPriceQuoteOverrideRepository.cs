using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

/// <summary>
/// Represents the IPriceQuoteOverrideRepository type.
/// </summary>
public interface IPriceQuoteOverrideRepository : IRepository<PriceQuoteOverride, Guid>
{
    Task<PriceQuoteOverride?> GetByQuoteIdAsync(Guid priceQuoteId, CancellationToken ct = default);
    Task<PriceQuoteOverride?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);
}
