using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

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
          CancellationToken ct = default) =>
        GetPagedCoreAsync(page, pageSize, search, tenantIds: null, includePlatformRows: true, ct);

    public Task<(IReadOnlyList<Team> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default) =>
        GetPagedCoreAsync(page, pageSize, search, tenantIds, includePlatformRows, ct);

    private async Task<(IReadOnlyList<Team> Items, int TotalCount)> GetPagedCoreAsync(
          int page,
          int pageSize,
          string? search,
          IReadOnlyList<Guid>? tenantIds,
          bool includePlatformRows,
          CancellationToken ct)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<Team>());

        if (tenantIds is not null)
        {
            query = query.Where(team => team.TenantId.HasValue && tenantIds.Contains(team.TenantId.Value));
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

        var items = await query
        .OrderByDescending(e => e.CreatedAt)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }
}
