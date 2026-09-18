using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

public interface IPriceSnapshotRepository : IRepository<PriceSnapshot, Guid>
{
    Task<PriceSnapshot?> GetByCaptureIdempotencyKeyAsync(string captureIdempotencyKey, CancellationToken ct = default);
}
