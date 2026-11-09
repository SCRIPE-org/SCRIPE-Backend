using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceEntry;

/// <summary>PriceEntry repository implementation.</summary>
/// <summary>
/// Represents the PriceEntryRepository type.
/// </summary>
public class PriceEntryRepository : Repository<Entity, Guid>, IPriceEntryRepository
{
    public PriceEntryRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByPriceBookVersionIdAsync(
        Guid priceBookVersionId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking().Where(e => e.PriceBookVersionId == priceBookVersionId).ToListAsync(ct);

    public async Task<Entity?> GetByVersionAndOfferingAsync(
        Guid priceBookVersionId,
        Guid offeringId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.PriceBookVersionId == priceBookVersionId && e.OfferingId == offeringId,
                ct
            );

    public async Task<IReadOnlyList<EffectivePriceBookEntry>> GetEffectiveByOfferingAsync(
        Guid offeringId,
        DateTime asOfUtc,
        CancellationToken ct = default
    ) =>
        await (
            from entry in Context.Set<Entity>().AsNoTracking()
            join version in Context
                .Set<CatalogPricing.Domain.Entities.PriceBookVersion>()
                .AsNoTracking()
                on entry.PriceBookVersionId equals version.Id
            join book in Context.Set<CatalogPricing.Domain.Entities.PriceBook>().AsNoTracking()
                on version.PriceBookId equals book.Id
            where
                entry.OfferingId == offeringId
                && version.Status == CatalogPricing.Domain.Entities.PriceBookVersionStatus.Published
                && book.Status == CatalogPricing.Domain.Entities.PriceBookStatus.Active
                && version.EffectiveFromUtc <= asOfUtc
                && (version.EffectiveToUtc == null || asOfUtc < version.EffectiveToUtc)
            select new EffectivePriceBookEntry(
                book.Id,
                version.Id,
                entry.OfferingId,
                entry.Priority,
                entry.UnitPrice,
                entry.CurrencyCode,
                version.EffectiveFromUtc,
                version.EffectiveToUtc
            )
        ).ToListAsync(ct);
}
