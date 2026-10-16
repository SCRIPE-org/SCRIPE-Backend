using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// StaffMember repository implementation
/// </summary>
public class StaffMemberRepository : Repository<StaffMember, Guid>, IStaffMemberRepository
{
    public StaffMemberRepository(HrmsDbContext context)
    : base(context) { }

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          string? sortBy = null,
          string? sortDirection = null,
          CancellationToken ct = default) =>
        GetPagedCoreAsync(page, pageSize, search, sortBy, sortDirection,
            tenantIds: null, includePlatformRows: true, emailSearchAliases: null, ct);

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default) =>
        GetPagedCoreAsync(page, pageSize, search, sortBy, sortDirection, tenantIds, includePlatformRows, emailSearchAliases, ct);

    private async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedCoreAsync(
          int page,
          int pageSize,
          string? search,
          string? sortBy,
          string? sortDirection,
          IReadOnlyList<Guid>? tenantIds,
          bool includePlatformRows,
          IReadOnlyList<string>? emailSearchAliases,
          CancellationToken ct)
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1) page = 1;
        if (pageSize < 1) pageSize = 1;

        var query = AsNoTracking().Where(new NotDeletedSpec<StaffMember>());

        if (tenantIds is not null)
        {
            query = query.Where(staff => staff.TenantId.HasValue && tenantIds.Contains(staff.TenantId.Value));
        }
        else if (!includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId.HasValue);
        }

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new StaffMemberSearchSpec(search, emailSearchAliases));
        }

        var totalCount = await query.CountAsync(ct);

        // Column sort is opt-in via sortBy/sortDirection (F-85). An unset or
        // unrecognized sortBy preserves the original default order exactly, so
        // this stays additive for any existing caller that omits both params.
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "firstname" => descending ? query.OrderByDescending(e => e.FirstName).ThenBy(e => e.Id) : query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            "lastname" => descending ? query.OrderByDescending(e => e.LastName).ThenBy(e => e.Id) : query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            "email" => descending ? query.OrderByDescending(e => e.Email).ThenBy(e => e.Id) : query.OrderBy(e => e.Email).ThenBy(e => e.Id),
            "jobtitle" => descending ? query.OrderByDescending(e => e.JobTitle).ThenBy(e => e.Id) : query.OrderBy(e => e.JobTitle).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };

        var items = await query
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToListAsync(ct);

        return (items, totalCount);
    }
}
