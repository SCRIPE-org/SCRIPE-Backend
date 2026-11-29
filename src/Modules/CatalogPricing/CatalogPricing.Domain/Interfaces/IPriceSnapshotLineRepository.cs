using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

/// <summary>
/// Represents the IPriceSnapshotLineRepository type.
/// </summary>
public interface IPriceSnapshotLineRepository : IRepository<PriceSnapshotLine, Guid>
{
    Task<IReadOnlyList<PriceSnapshotLine>> GetBySnapshotIdAsync(
        Guid priceSnapshotId,
        CancellationToken ct = default
    );
}
