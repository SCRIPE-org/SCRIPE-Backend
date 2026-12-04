using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Domain.Specifications;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// StaffCompetency repository implementation
/// </summary>
public class StaffCompetencyRepository
    : Repository<StaffCompetency, Guid>,
        IStaffCompetencyRepository
{
    public StaffCompetencyRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<StaffCompetency> Items, int TotalCount)> GetPagedAsync(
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

        var query = AsNoTracking().Where(new NotDeletedSpec<StaffCompetency>());

        if (!string.IsNullOrEmpty(search))
        {
            query = query.Where(new StaffCompetencySearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        // Column sort is opt-in via sortBy/sortDirection (F-85). An unset or
        // unrecognized sortBy preserves the original default order exactly, so
        // this stays additive for any existing caller that omits both params.
        var descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy?.ToLowerInvariant() switch
        {
            "competencyname" => descending
                ? query.OrderByDescending(e => e.CompetencyName)
                : query.OrderBy(e => e.CompetencyName),
            "level" => descending
                ? query.OrderByDescending(e => e.Level)
                : query.OrderBy(e => e.Level),
            "staffmemberid" => descending
                ? query.OrderByDescending(e => e.StaffMemberId)
                : query.OrderBy(e => e.StaffMemberId),
            _ => query.OrderByDescending(e => e.CreatedAt),
        };
        query = ((IOrderedQueryable<StaffCompetency>)query).ThenBy(e => e.Id);

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return (items, totalCount);
    }
}
