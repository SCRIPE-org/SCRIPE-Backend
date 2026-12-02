using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the PriceSnapshotRepository type.
/// </summary>
public sealed class PriceSnapshotRepository
    : Repository<PriceSnapshot, Guid>,
        IPriceSnapshotRepository
{
    public PriceSnapshotRepository(CatalogPricingDbContext context)
        : base(context) { }

    public Task<PriceSnapshot?> GetByCaptureIdempotencyKeyAsync(
        Guid tenantId,
        string captureIdempotencyKey,
        CancellationToken ct = default
    ) =>
        AsNoTracking()
            .FirstOrDefaultAsync(
                entity =>
                    entity.TenantId == tenantId
                    && entity.CaptureIdempotencyKey == captureIdempotencyKey,
                ct
            );
}
