using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceQuoteLine;

/// <summary>PriceQuoteLine repository interface.</summary>
/// <summary>
/// Represents the IPriceQuoteLineRepository type.
/// </summary>
public interface IPriceQuoteLineRepository : IRepository<Entity, Guid>
{
    /// <summary>All lines of a given quote, in <see cref="Entity.SortOrder"/> order.</summary>
    Task<IReadOnlyList<Entity>> GetByQuoteIdAsync(Guid priceQuoteId, CancellationToken ct = default);
}
