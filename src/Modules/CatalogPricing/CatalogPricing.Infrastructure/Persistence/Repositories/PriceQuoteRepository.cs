using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceQuote;

/// <summary>PriceQuote repository implementation.</summary>
/// <summary>
/// Represents the PriceQuoteRepository type.
/// </summary>
public class PriceQuoteRepository : Repository<Entity, Guid>, IPriceQuoteRepository
{
    public PriceQuoteRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<bool> QuoteNumberExistsAsync(
        string quoteNumber,
        CancellationToken ct = default
    ) => await AsNoTracking().AnyAsync(e => e.QuoteNumber == quoteNumber, ct);

    public async Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithExpiredActiveQuotesAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(e =>
                e.TenantId != null
                && e.Status == PriceQuoteStatus.Active
                && e.ExpiresAtUtc <= asOfUtc
            )
            .Select(e => e.TenantId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Entity>> GetExpiredActiveQuotesForTenantAsync(
        Guid tenantId,
        DateTime asOfUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTrackingIgnoreFilters()
            .Where(e =>
                e.TenantId == tenantId
                && e.Status == PriceQuoteStatus.Active
                && e.ExpiresAtUtc <= asOfUtc
            )
            .ToListAsync(ct);

    public async Task<int> TryExpireAsync(
        Guid tenantId,
        Guid quoteId,
        DateTime asOfUtc,
        CancellationToken ct = default
    ) =>
        await AsQueryableIgnoreFilters()
            .Where(e =>
                e.Id == quoteId
                && e.TenantId == tenantId
                && e.Status == PriceQuoteStatus.Active
                && e.ExpiresAtUtc <= asOfUtc
            )
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(e => e.Status, PriceQuoteStatus.Expired),
                ct
            );

    public async Task<Entity?> GetByCalculationIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .FirstOrDefaultAsync(entity => entity.CalculationIdempotencyKey == idempotencyKey, ct);
}
