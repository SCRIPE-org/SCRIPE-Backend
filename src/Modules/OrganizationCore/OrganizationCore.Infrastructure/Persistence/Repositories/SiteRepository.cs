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
/// Site repository implementation
/// </summary>
public class SiteRepository : Repository<Site, Guid>, ISiteRepository
{
    public SiteRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) => GetPagedSortedAsync(page, pageSize, search, sortBy: null, sortDirection: null, ct);

    public Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            allowedBranchIds: null,
            sortBy,
            sortDirection,
            ct
        );

    public async Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(new NotDeletedSpec<Site>())
            .Select(s => s.BranchId)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedCoreAsync(page, pageSize, search, allowedBranchIds, sortBy, sortDirection, ct);

    private async Task<(IReadOnlyList<Site> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Site>());

        if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (Array.Empty<Site>(), 0);
            }

            query = query.Where(s => allowedBranchIds.Contains(s.BranchId));
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new SiteSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<Site> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "name" => descending
                ? query.OrderByDescending(e => e.Name)
                : query.OrderBy(e => e.Name),
            "timezone" => descending
                ? query.OrderByDescending(e => e.TimeZone)
                : query.OrderBy(e => e.TimeZone),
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
}
