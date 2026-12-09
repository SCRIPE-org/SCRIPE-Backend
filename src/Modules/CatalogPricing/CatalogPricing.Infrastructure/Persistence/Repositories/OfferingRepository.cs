using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.Offering;

/// <summary>Offering repository implementation.</summary>
public class OfferingRepository : Repository<Entity, Guid>, IOfferingRepository
{
    public OfferingRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByCatalogItemIdAsync(
        Guid catalogItemId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.CatalogItemId == catalogItemId).ToListAsync(ct);

    public async Task<IReadOnlyList<OfferingScopeCandidate>> GetScopeCandidatesAsync(
        OfferingStatus? status,
        Guid? branchFilterId,
        CancellationToken ct = default
    )
    {
        var query = BuildFilteredQuery(status, branchFilterId);
        return await query
            .Select(e => new OfferingScopeCandidate(e.Id, e.BranchId, e.SiteId, e.DepartmentId))
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetScopedPagedAsync(
        OfferingStatus? status,
        Guid? branchFilterId,
        bool isTenantWide,
        IReadOnlyCollection<Guid> allowedBranchIds,
        IReadOnlyCollection<Guid> allowedDepartmentIds,
        IReadOnlyCollection<Guid> allowedSiteIds,
        IReadOnlyCollection<Guid> allowedOfferingIds,
        int page,
        int pageSize,
        IReadOnlyCollection<Guid>? disallowedOfferingIds = null,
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
            var hasOfferings = allowedOfferingIds.Count > 0;
            var hasBlocked = disallowedOfferingIds is { Count: > 0 };
            var blocked = disallowedOfferingIds ?? Array.Empty<Guid>();
            if (!hasBranches && !hasDepts && !hasSites && !hasOfferings)
                return ([], 0);

            query = query.Where(e =>
                (
                    e.BranchId.HasValue
                    || e.DepartmentId.HasValue
                    || e.SiteId.HasValue
                    || (hasOfferings && allowedOfferingIds.Contains(e.Id))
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
                && (!hasBlocked || !blocked.Contains(e.Id))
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

    private IQueryable<Entity> BuildFilteredQuery(OfferingStatus? status, Guid? branchFilterId)
    {
        var query = AsNoTracking().Where(e => !e.IsDeleted);
        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (branchFilterId.HasValue)
            query = query.Where(e => e.BranchId == branchFilterId.Value);

        return query;
    }
}
