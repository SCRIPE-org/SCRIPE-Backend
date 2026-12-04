using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// BusinessUnit repository implementation
/// </summary>
public class BusinessUnitRepository : Repository<BusinessUnit, Guid>, IBusinessUnitRepository
{
    public BusinessUnitRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<BusinessUnit> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedSortedAsync(page, pageSize, search, sortBy: null, sortDirection: null, ct);

    public async Task<(IReadOnlyList<BusinessUnit> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<BusinessUnit>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new BusinessUnitSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<BusinessUnit> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "name" => descending
                ? query.OrderByDescending(e => e.Name)
                : query.OrderBy(e => e.Name),
            "isactive" => descending
                ? query.OrderByDescending(e => e.IsActive)
                : query.OrderBy(e => e.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt)
                : query.OrderBy(e => e.CreatedAt),
            _ => query.OrderByDescending(e => e.CreatedAt),
        };

        var items = await ordered
            .ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(
        Guid startId,
        CancellationToken ct = default
    )
    {
        var ancestors = new List<Guid>();
        var currentId = (Guid?)startId;
        // Bounded by a generous depth cap rather than an unconditional loop: a corrupt/cyclic
        // chain already in the store must never hang this walk.
        for (var depth = 0; depth < 1000; depth++)
        {
            var parentId = await AsNoTracking()
                .Where(e => e.Id == currentId!.Value)
                .Select(e => e.ParentBusinessUnitId)
                .FirstOrDefaultAsync(ct);

            if (!parentId.HasValue)
            {
                break;
            }

            ancestors.Add(parentId.Value);
            currentId = parentId;
        }

        return ancestors;
    }

    public async Task<bool> HasChildrenAsync(Guid businessUnitId, CancellationToken ct = default)
    {
        var hasChildBusinessUnits = await AsNoTracking()
            .AnyAsync(e => e.ParentBusinessUnitId == businessUnitId, ct);
        if (hasChildBusinessUnits)
        {
            return true;
        }

        return await Context
            .Set<Branch>()
            .AnyAsync(e => e.BusinessUnitId == businessUnitId && !e.IsDeleted, ct);
    }
}
