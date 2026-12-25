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
        Dictionary<Guid, string> StaffNameById,
        IReadOnlyList<Guid>? ScopedStaffIds
    );

    private static async Task<List<TRow>> ExecuteStaffScopedQueryAsync<TRow>(
        IReadOnlyList<Guid>? scopedStaffIds,
        Func<IReadOnlyCollection<Guid>?, Task<List<TRow>>> executeBatch
    )
    {
        if (scopedStaffIds is null)
            return await executeBatch(null);

        if (scopedStaffIds.Count == 0)
            return [];

        if (scopedStaffIds.Count <= 500)
            return await executeBatch(scopedStaffIds);

        var results = new List<TRow>();
        foreach (var batch in scopedStaffIds.Chunk(500))
        {
            results.AddRange(await executeBatch(batch));
        }

        return results;
    }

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
        HashSet<Guid>? allowedBranchSet,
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
        else if (allowedBranchSet is not null)
        {
            // Single SQL snapshot across >500 branches avoids cross-chunk transfer duplication or omission.
            var allBranchStaff = await ProjectStaffAsync(
                baseStaffQuery.Where(s => s.HomeBranchId.HasValue),
                ct
            );
            staffList = allBranchStaff
                .Where(s => allowedBranchSet.Contains(s.HomeBranchId!.Value))
                .ToList();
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
                && (!s.EndDate.HasValue || s.EndDate.Value.Date > todayDate)
                && s.ProbationEndDate.HasValue
                && s.ProbationEndDate.Value.Date >= todayDate
                && s.ProbationOutcome != "Passed"
                && s.ProbationOutcome != "Failed"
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

        // Freeze the captured staff membership so every downstream overview metric (contracts,
        // leaves, compensation, attendance, schedules) evaluates the exact same staff snapshot.
        IReadOnlyList<Guid>? scopedStaffIds =
            branchId.HasValue || allowedBranchIds is not null
                ? allScopedStaffIdSet.ToArray()
                : null;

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
            staffNameById,
            scopedStaffIds
        );
    }
}
