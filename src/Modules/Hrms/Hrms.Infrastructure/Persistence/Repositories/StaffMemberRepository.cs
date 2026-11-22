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
            emailSearchAliases: null,
            useResolvedLookupScope: false,
            ct
        );

    public Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            tenantIds,
            includePlatformRows,
            emailSearchAliases,
            useResolvedLookupScope: true,
            ct
        );

    public async Task<StaffMember?> GetLookupByIdAsync(
        Guid staffMemberId,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<StaffMember>()
            .IgnoreQueryFilters()
            .Where(staff => !staff.IsDeleted)
            .AsNoTracking();

        if (tenantIds is not null)
        {
            if (tenantIds.Count == 0)
            {
                return null;
            }

            query = query.Where(staff =>
                staff.TenantId.HasValue && tenantIds.Contains(staff.TenantId.Value)
            );
        }
        else if (includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId == null);
        }
        else
        {
            return null;
        }

        return await query.FirstOrDefaultAsync(staff => staff.Id == staffMemberId, ct);
    }

    private async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases,
        bool useResolvedLookupScope,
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

        var query = useResolvedLookupScope
            ? Context
                .Set<StaffMember>()
                .IgnoreQueryFilters()
                .Where(staff => !staff.IsDeleted)
                .AsNoTracking()
            : AsNoTracking().Where(new NotDeletedSpec<StaffMember>());

        if (tenantIds is not null)
        {
            query = query.Where(staff =>
                staff.TenantId.HasValue && tenantIds.Contains(staff.TenantId.Value)
            );
        }
        else if (useResolvedLookupScope && includePlatformRows)
        {
            query = query.Where(staff => staff.TenantId == null);
        }
        else if (useResolvedLookupScope)
        {
            return (Array.Empty<StaffMember>(), 0);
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
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<StaffMember>(), totalCount);
        }

        // Column sort is opt-in via sortBy/sortDirection (F-85). An unset or
        // unrecognized sortBy preserves the original default order exactly, so
        // this stays additive for any existing caller that omits both params.
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "firstname" => descending
                ? query.OrderByDescending(e => e.FirstName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            "lastname" => descending
                ? query.OrderByDescending(e => e.LastName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            "email" => descending
                ? query.OrderByDescending(e => e.Email).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Email).ThenBy(e => e.Id),
            "jobtitle" => descending
                ? query.OrderByDescending(e => e.JobTitle).ThenBy(e => e.Id)
                : query.OrderBy(e => e.JobTitle).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };

        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }
}
