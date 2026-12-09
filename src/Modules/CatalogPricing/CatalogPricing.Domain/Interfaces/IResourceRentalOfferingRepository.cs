using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.ResourceRentalOffering;

/// <summary>ResourceRentalOffering repository interface.</summary>
/// <summary>
/// Represents the IResourceRentalOfferingRepository type.
/// </summary>
public interface IResourceRentalOfferingRepository : IRepository<Entity, Guid>
{
    /// <summary>The rental specialization row for a given offering (1:1), or null when the offering
    /// is not a resource-rental offering.</summary>
    Task<Entity?> GetByOfferingIdAsync(Guid offeringId, CancellationToken ct = default);

    /// <summary>Rental offerings referencing a given cross-module
    /// <c>ResourceSchedulingBooking.SchedulableResource</c> id.</summary>
    Task<IReadOnlyList<Entity>> GetByResourceIdAsync(
        Guid resourceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads rental offerings for an operational configuration mutation. The returned entities are
    /// tracked so EF preserves their persisted <see cref="Entity.Version"/> as the optimistic
    /// concurrency predicate when a caller advances it.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByResourceIdForUpdateAsync(
        Guid resourceId,
        CancellationToken ct = default
    );

    /// <summary>Batch-resolves rental specialization rows keyed by OfferingId.</summary>
    Task<IReadOnlyList<Entity>> GetByOfferingIdsAsync(
        IReadOnlyCollection<Guid> offeringIds,
        CancellationToken ct = default
    );
}
