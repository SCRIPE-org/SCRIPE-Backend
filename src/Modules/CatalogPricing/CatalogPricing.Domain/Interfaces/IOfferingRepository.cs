using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.Offering;

/// <summary>Offering repository interface.</summary>
/// <summary>
/// Represents the IOfferingRepository type.
/// </summary>
public interface IOfferingRepository : IRepository<Entity, Guid>
{
    /// <summary>Offerings configured under a given catalog item.</summary>
    Task<IReadOnlyList<Entity>> GetByCatalogItemIdAsync(
        Guid catalogItemId,
        CancellationToken ct = default
    );
}
