using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceBookVersion;

/// <summary>PriceBookVersion repository implementation.</summary>
/// <summary>
/// Represents the PriceBookVersionRepository type.
/// </summary>
public class PriceBookVersionRepository : Repository<Entity, Guid>, IPriceBookVersionRepository
{
    public PriceBookVersionRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByPriceBookIdAsync(
        Guid priceBookId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.PriceBookId == priceBookId)
            .OrderByDescending(e => e.VersionNumber)
            .ToListAsync(ct);

    public async Task<int> GetMaxVersionNumberAsync(
        Guid priceBookId,
        CancellationToken ct = default
    )
    {
        // Query DbSet directly (keeps global TenantId filter, includes soft-deleted versions for monotonic numbering).
        var versions = await DbSet
            .AsNoTracking()
            .Where(e => e.PriceBookId == priceBookId)
            .Select(e => (int?)e.VersionNumber)
            .ToListAsync(ct);

        return versions.Count == 0 ? 0 : versions.Max() ?? 0;
    }

    public async Task<Entity?> GetEffectiveVersionAsync(
        Guid priceBookId,
        DateTime asOfUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e =>
                e.PriceBookId == priceBookId
                && e.Status == PriceBookVersionStatus.Published
                && e.EffectiveFromUtc <= asOfUtc
                && (e.EffectiveToUtc == null || asOfUtc < e.EffectiveToUtc)
            )
            .OrderByDescending(e => e.EffectiveFromUtc)
            .FirstOrDefaultAsync(ct);

    public async Task<Entity?> GetByConfigurationIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                entity => entity.ConfigurationIdempotencyKey == idempotencyKey,
                ct
            );
}
