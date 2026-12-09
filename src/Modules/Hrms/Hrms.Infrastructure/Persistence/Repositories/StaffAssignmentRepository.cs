using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// StaffAssignment repository implementation
/// </summary>
public class StaffAssignmentRepository
    : Repository<StaffAssignment, Guid>,
        IStaffAssignmentRepository
{
    public StaffAssignmentRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<StaffAssignment> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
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

        var query = BuildFilteredSortedQuery(search, sortBy, sortDirection);
        var totalCount = await query.CountAsync(ct);

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<StaffAssignment>> GetOrderedAsync(
        string? search = null,
        string? sortBy = null,
        string? sortDirection = null,
        CancellationToken ct = default
    ) => await BuildFilteredSortedQuery(search, sortBy, sortDirection).ToListAsync(ct);

    private IQueryable<StaffAssignment> BuildFilteredSortedQuery(
        string? search,
        string? sortBy,
        string? sortDirection
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<StaffAssignment>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new StaffAssignmentSearchSpec(search));
        }

        // Column sort is opt-in via sortBy/sortDirection (F-85). An unset or
        // unrecognized sortBy preserves the original default order exactly, so
        // this stays additive for any existing caller that omits both params.
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "staffmemberid" => descending
                ? query.OrderByDescending(e => e.StaffMemberId)
                : query.OrderBy(e => e.StaffMemberId),
            "organizationunitid" => descending
                ? query.OrderByDescending(e => e.OrganizationUnitId)
                : query.OrderBy(e => e.OrganizationUnitId),
            "assignmenttype" => descending
                ? query.OrderByDescending(e => e.AssignmentType)
                : query.OrderBy(e => e.AssignmentType),
            "validfrom" => descending
                ? query.OrderByDescending(e => e.ValidFrom)
                : query.OrderBy(e => e.ValidFrom),
            "validto" => descending
                ? query.OrderByDescending(e => e.ValidTo)
                : query.OrderBy(e => e.ValidTo),
            _ => query.OrderByDescending(e => e.CreatedAt),
        };
        return ((IOrderedQueryable<StaffAssignment>)query).ThenBy(e => e.Id);
    }
}
