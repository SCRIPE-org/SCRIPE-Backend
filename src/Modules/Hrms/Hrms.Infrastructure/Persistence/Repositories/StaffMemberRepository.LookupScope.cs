using Hrms.Domain.Entities;
using Hrms.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// Operational branch-scoped lookup queries pushed down to SQL for HRMS staff members.
/// </summary>
public partial class StaffMemberRepository
{
    public async Task<
        IReadOnlyList<(Guid TenantId, Guid BranchId)>
    > GetLookupDistinctBranchPairsAsync(
        IReadOnlyCollection<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
        {
            return Array.Empty<(Guid TenantId, Guid BranchId)>();
        }

        var rows = await Context
            .Set<StaffMember>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(staff =>
                !staff.IsDeleted
                && staff.TenantId.HasValue
                && tenantIds.Contains(staff.TenantId.Value)
                && staff.HomeBranchId.HasValue
                && staff.HomeBranchId != Guid.Empty
            )
            .Select(staff => new
            {
                TenantId = staff.TenantId!.Value,
                BranchId = staff.HomeBranchId!.Value,
            })
            .Distinct()
            .ToListAsync(ct);

        return rows.Select(r => (r.TenantId, r.BranchId)).ToList();
    }

    public Task<(
        IReadOnlyList<StaffMember> Items,
        int TotalCount
    )> GetLookupPagedOperationalScopedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows,
        IReadOnlyList<string>? emailSearchAliases = null,
        CancellationToken ct = default
    )
    {
        var hasTenantWide = tenantWideIds.Count > 0;
        var hasRestrictedBranches = restrictedTenantIds.Count > 0 && allowedBranchIds.Count > 0;
        if (!hasTenantWide && !hasRestrictedBranches && !includePlatformRows)
        {
            return Task.FromResult<(IReadOnlyList<StaffMember> Items, int TotalCount)>(
                (Array.Empty<StaffMember>(), 0)
            );
        }

        var query = Context
            .Set<StaffMember>()
            .IgnoreQueryFilters()
            .Where(staff => !staff.IsDeleted)
            .AsNoTracking();

        query = query.Where(staff =>
            (staff.TenantId == null && includePlatformRows)
            || (
                staff.TenantId.HasValue
                && (
                    (hasTenantWide && tenantWideIds.Contains(staff.TenantId.Value))
                    || (
                        hasRestrictedBranches
                        && restrictedTenantIds.Contains(staff.TenantId.Value)
                        && staff.HomeBranchId.HasValue
                        && allowedBranchIds.Contains(staff.HomeBranchId.Value)
                    )
                )
            )
        );

        return ExecutePagedQueryAsync(
            query,
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            emailSearchAliases,
            ct
        );
    }

    private async Task<(IReadOnlyList<StaffMember> Items, int TotalCount)> ExecutePagedQueryAsync(
        IQueryable<StaffMember> query,
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<string>? emailSearchAliases,
        CancellationToken ct
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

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

        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "fullname" or "name" => descending
                ? query
                    .OrderByDescending(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.FullName ?? (e.FirstName + " " + e.LastName))
                    .ThenBy(e => e.Id),
            "firstname" => descending
                ? query.OrderByDescending(e => e.FirstName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.FirstName).ThenBy(e => e.Id),
            "lastname" => descending
                ? query.OrderByDescending(e => e.LastName).ThenBy(e => e.Id)
                : query.OrderBy(e => e.LastName).ThenBy(e => e.Id),
            "email" => descending
                ? query.OrderByDescending(e => e.Email).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Email).ThenBy(e => e.Id),
            "phone" => descending
                ? query.OrderByDescending(e => e.Phone).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Phone).ThenBy(e => e.Id),
            "status" => descending
                ? query
                    .OrderByDescending(e => e.IsActive)
                    .ThenBy(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e => e.IsActive)
                    .ThenByDescending(e => e.EndDate)
                    .ThenBy(e => e.HireDate)
                    .ThenBy(e => e.Id),
            "jobtitle" => descending
                ? query.OrderByDescending(e => e.JobTitle).ThenBy(e => e.Id)
                : query.OrderBy(e => e.JobTitle).ThenBy(e => e.Id),
            _ => query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id),
        };

        var items = await query.Skip((int)offset).Take(pageSize).ToListAsync(ct);
        return (items, totalCount);
    }
}
