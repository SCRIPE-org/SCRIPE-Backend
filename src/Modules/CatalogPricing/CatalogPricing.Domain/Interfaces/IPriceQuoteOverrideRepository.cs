using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

/// <summary>
/// Represents the IPriceQuoteOverrideRepository type.
/// </summary>
public interface IPriceQuoteOverrideRepository : IRepository<PriceQuoteOverride, Guid>
{
    Task<PriceQuoteOverride?> GetByQuoteIdAsync(Guid priceQuoteId, CancellationToken ct = default);
    Task<PriceQuoteOverride?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );
}
