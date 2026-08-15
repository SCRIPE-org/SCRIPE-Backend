using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PriceEntry;

/// <summary>PriceEntry repository interface.</summary>
public interface IPriceEntryRepository : IRepository<Entity, Guid>
{
    /// <summary>All price entries within a given price book version.</summary>
    Task<IReadOnlyList<Entity>> GetByPriceBookVersionIdAsync(Guid priceBookVersionId, CancellationToken ct = default);

    /// <summary>The entry for a given offering within a given price book version, or null when the
    /// version carries no price for that offering.</summary>
    Task<Entity?> GetByVersionAndOfferingAsync(Guid priceBookVersionId, Guid offeringId, CancellationToken ct = default);
}
