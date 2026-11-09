using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

/// <summary>
/// Represents the IPriceSnapshotRepository type.
/// </summary>
public interface IPriceSnapshotRepository : IRepository<PriceSnapshot, Guid>
{
    Task<PriceSnapshot?> GetByCaptureIdempotencyKeyAsync(
        Guid tenantId,
        string captureIdempotencyKey,
        CancellationToken ct = default
    );
}
