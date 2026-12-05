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
/// Team repository implementation
/// </summary>
public class TeamRepository : Repository<Team, Guid>, ITeamRepository
{
    public TeamRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy: null,
            sortDirection: null,
            tenantIds: null,
            includePlatformRows: true,
            ct
        );

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedSortedAsync(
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
            sortBy,
            sortDirection,
            tenantIds: null,
            includePlatformRows: true,
            ct
        );

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy: null,
            sortDirection: null,
            tenantIds,
            includePlatformRows,
            ct
        );

    public async Task<Team?> GetLookupByIdAsync(
        Guid teamId,
        IReadOnlyList<Guid>? tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds is null)
        {
            // Platform scope remains bounded by the ambient platform filter (TenantId == null).
            return await GetByIdAsync(teamId, ct);
        }

        if (tenantIds.Count == 0)
        {
            return null;
        }

        // The registry authorized this exact tenant list. Restore tenant and soft-delete predicates
        // in SQL after bypassing the narrower ambient home-tenant filter for hierarchy reads.
        return await Context
            .Set<Team>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(team =>
                !team.IsDeleted && team.TenantId.HasValue && tenantIds.Contains(team.TenantId.Value)
            )
            .FirstOrDefaultAsync(team => team.Id == teamId, ct);
    }

    private async Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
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
        if (pageSize > 100)
            pageSize = 100;

        var baseQuery = tenantIds is null ? AsNoTracking() : AsNoTrackingIgnoreFilters();
        var query = baseQuery.Where(new NotDeletedSpec<Team>());

        if (tenantIds is not null)
        {
            query = query.Where(team =>
                team.TenantId.HasValue && tenantIds.Contains(team.TenantId.Value)
            );
        }
        else if (!includePlatformRows)
        {
            query = query.Where(team => team.TenantId.HasValue);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new TeamSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<Team> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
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
}
