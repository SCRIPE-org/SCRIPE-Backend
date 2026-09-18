using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

public sealed class PriceSnapshotRepository : Repository<PriceSnapshot, Guid>, IPriceSnapshotRepository
{
    public PriceSnapshotRepository(CatalogPricingDbContext context) : base(context)
    {
    }

    public Task<PriceSnapshot?> GetByCaptureIdempotencyKeyAsync(
        string captureIdempotencyKey,
        CancellationToken ct = default) =>
        AsNoTracking().FirstOrDefaultAsync(entity => entity.CaptureIdempotencyKey == captureIdempotencyKey, ct);
}
