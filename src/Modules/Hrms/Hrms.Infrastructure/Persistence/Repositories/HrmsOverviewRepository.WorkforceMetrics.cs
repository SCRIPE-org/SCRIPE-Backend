using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// Single-pass StaffMembers projection and workforce count aggregation for <see cref="HrmsOverviewRepository"/>.
/// </summary>
public partial class HrmsOverviewRepository
{
    private sealed record WorkforceAggregationResult(
        WorkforceOverviewCounts Workforce,
        HashSet<Guid> ActiveStaffIdSet,
        HashSet<Guid> AllScopedStaffIdSet,
        Dictionary<Guid, string> StaffNameById,
        IQueryable<Guid>? ScopedStaffIdsQuery,
        bool FilterInMemoryByStaff
    );

    private sealed record StaffProjectionRow(
        Guid Id,
        bool IsActive,
        DateTime HireDate,
        DateTime? EndDate,
        DateTime? ProbationEndDate,
        string? ProbationOutcome,
        Guid? HomeBranchId,
        Guid? PrimaryDepartmentId,
        string? FullName,
        string FirstName,
        string LastName
    );

    private static Task<List<StaffProjectionRow>> ProjectStaffAsync(
        IQueryable<StaffMember> query,
        CancellationToken ct
    ) =>
        query
            .Select(s => new StaffProjectionRow(
                s.Id,
                s.IsActive,
                s.HireDate,
                s.EndDate,
                s.ProbationEndDate,
                s.ProbationOutcome,
                s.HomeBranchId,
                s.PrimaryDepartmentId,
                s.FullName,
                s.FirstName,
                s.LastName
            ))
            .ToListAsync(ct);

    private async Task<WorkforceAggregationResult> LoadWorkforceMetricsAsync(
        DateTime todayDate,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        var baseStaffQuery = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);
        List<StaffProjectionRow> staffList;
        if (branchId.HasValue)
        {
            staffList = await ProjectStaffAsync(
                baseStaffQuery.Where(s => s.HomeBranchId == branchId.Value),
                ct
            );
        }
        else if (allowedBranchIds is { Count: 0 })
        {
            staffList = [];
        }
        else if (allowedBranchIds is { Count: <= 500 })
        {
            staffList = await ProjectStaffAsync(
                baseStaffQuery.Where(s =>
                    s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
                ),
                ct
            );
        }
        else if (allowedBranchIds is not null)
        {
            staffList = [];
            foreach (var branchBatch in allowedBranchIds.Distinct().Chunk(500))
            {
                staffList.AddRange(
                    await ProjectStaffAsync(
                        baseStaffQuery.Where(s =>
                            s.HomeBranchId.HasValue && branchBatch.Contains(s.HomeBranchId.Value)
                        ),
                        ct
                    )
                );
            }
        }
        else
        {
            staffList = await ProjectStaffAsync(baseStaffQuery, ct);
        }

        var activeStaffIdSet = new HashSet<Guid>();
        var allScopedStaffIdSet = new HashSet<Guid>(staffList.Count);
        var staffNameById = new Dictionary<Guid, string>(staffList.Count);
        var branchCounts = new Dictionary<Guid, int>();
        var departmentCounts = new Dictionary<Guid, int>();
        var activeCount = 0;
        var probationCount = 0;
        var pendingStartCount = 0;
        var endedCount = 0;

        foreach (var s in staffList)
        {
            allScopedStaffIdSet.Add(s.Id);
            staffNameById[s.Id] = !string.IsNullOrWhiteSpace(s.FullName)
                ? s.FullName
                : $"{s.FirstName} {s.LastName}".Trim();

            if (
                s.IsActive
                && (!s.EndDate.HasValue || s.EndDate.Value.Date > todayDate)
                && s.HireDate.Date <= todayDate
            )
            {
                activeCount++;
                activeStaffIdSet.Add(s.Id);
            }
            if (
                s.IsActive
                && s.ProbationEndDate.HasValue
                && s.ProbationEndDate.Value.Date >= todayDate
                && s.ProbationOutcome != "Passed"
            )
            {
                probationCount++;
            }
            if (s.IsActive && s.HireDate.Date > todayDate)
                pendingStartCount++;
            if (!s.IsActive || (s.EndDate.HasValue && s.EndDate.Value.Date <= todayDate))
                endedCount++;
            if (s.HomeBranchId.HasValue)
                branchCounts[s.HomeBranchId.Value] =
                    branchCounts.GetValueOrDefault(s.HomeBranchId.Value) + 1;
            if (s.PrimaryDepartmentId.HasValue)
                departmentCounts[s.PrimaryDepartmentId.Value] =
                    departmentCounts.GetValueOrDefault(s.PrimaryDepartmentId.Value) + 1;
        }

        IQueryable<Guid>? scopedStaffIdsQuery =
            branchId.HasValue
                ? baseStaffQuery.Where(s => s.HomeBranchId == branchId.Value).Select(s => s.Id)
            : allowedBranchIds is { Count: > 0 and <= 500 }
                ? baseStaffQuery
                    .Where(s =>
                        s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
                    )
                    .Select(s => s.Id)
            : null;
        var filterInMemoryByStaff =
            (branchId.HasValue || allowedBranchIds is not null) && scopedStaffIdsQuery is null;

        return new WorkforceAggregationResult(
            new WorkforceOverviewCounts(
                staffList.Count,
                activeCount,
                probationCount,
                pendingStartCount,
                endedCount,
                branchCounts,
                departmentCounts
            ),
            activeStaffIdSet,
            allScopedStaffIdSet,
            staffNameById,
            scopedStaffIdsQuery,
            filterInMemoryByStaff
        );
    }
}
