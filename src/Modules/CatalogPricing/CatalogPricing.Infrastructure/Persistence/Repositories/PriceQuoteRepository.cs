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

    public async Task<IReadOnlyList<PriceQuoteScopeCandidate>> GetScopeCandidatesAsync(
        PriceQuoteStatus? status,
        Guid? branchFilterId,
        CancellationToken ct = default
    ) =>
        await BuildFilteredQuery(status, branchFilterId)
            .Select(e => new PriceQuoteScopeCandidate(
                e.Id,
                e.BranchId,
                e.SiteId,
                e.DepartmentId,
                e.FacilityResourceProfileId,
                e.SchedulableResourceId
            ))
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetScopedPagedAsync(
        PriceQuoteStatus? status,
        Guid? branchFilterId,
        bool isTenantWide,
        IReadOnlyCollection<Guid> allowedBranchIds,
        IReadOnlyCollection<Guid> allowedDepartmentIds,
        IReadOnlyCollection<Guid> allowedSiteIds,
        IReadOnlyCollection<Guid> allowedProfileIds,
        IReadOnlyCollection<Guid> allowedResourceIds,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var boundedPage = Math.Max(1, page);
        var boundedSize = Math.Clamp(pageSize, 1, 100);
        var query = BuildFilteredQuery(status, branchFilterId);

        if (!isTenantWide)
        {
            var hasBranches = allowedBranchIds.Count > 0;
            var hasDepts = allowedDepartmentIds.Count > 0;
            var hasSites = allowedSiteIds.Count > 0;
            var hasProfiles = allowedProfileIds.Count > 0;
            var hasResources = allowedResourceIds.Count > 0;
            if (!hasBranches && !hasDepts && !hasSites && !hasProfiles && !hasResources)
                return ([], 0);

            query = query.Where(e =>
                (
                    e.BranchId.HasValue
                    || e.DepartmentId.HasValue
                    || e.SiteId.HasValue
                    || e.FacilityResourceProfileId.HasValue
                    || e.SchedulableResourceId.HasValue
                )
                && (
                    !e.BranchId.HasValue
                    || (hasBranches && allowedBranchIds.Contains(e.BranchId.Value))
                )
                && (
                    !e.DepartmentId.HasValue
                    || (hasDepts && allowedDepartmentIds.Contains(e.DepartmentId.Value))
                )
                && (!e.SiteId.HasValue || (hasSites && allowedSiteIds.Contains(e.SiteId.Value)))
                && (
                    !e.FacilityResourceProfileId.HasValue
                    || (
                        hasProfiles && allowedProfileIds.Contains(e.FacilityResourceProfileId.Value)
                    )
                )
                && (
                    !e.SchedulableResourceId.HasValue
                    || (hasResources && allowedResourceIds.Contains(e.SchedulableResourceId.Value))
                )
            );
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Skip((boundedPage - 1) * boundedSize)
            .Take(boundedSize)
            .ToListAsync(ct);

        return (items, total);
    }

    private IQueryable<Entity> BuildFilteredQuery(PriceQuoteStatus? status, Guid? branchFilterId)
    {
        var query = AsNoTracking().Where(e => !e.IsDeleted);
        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (branchFilterId.HasValue)
            query = query.Where(e => e.BranchId == branchFilterId.Value);

        return query;
    }
}
