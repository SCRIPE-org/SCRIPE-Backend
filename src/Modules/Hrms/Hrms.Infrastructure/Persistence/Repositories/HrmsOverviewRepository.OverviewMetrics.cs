using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// Consolidated overview aggregation queries for <see cref="HrmsOverviewRepository"/>.
/// Limits overview evaluation to single-pass AsNoTracking projections per source table
/// with SQL-pushed joins/subqueries and Oracle-safe 500-item chunking.
/// </summary>
public partial class HrmsOverviewRepository
{
    private async Task<HrmsOverviewRawData> GetOverviewDataCoreAsync(
        DateOnly asOfDate,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        var today = asOfDate.ToDateTime(TimeOnly.MinValue);
        var todayDate = today.Date;
        var endRange30 = today.AddDays(30).Date;
        var endRange60 = today.AddDays(60).Date;
        var allowedBranchSet = allowedBranchIds is not null
            ? new HashSet<Guid>(allowedBranchIds)
            : null;

        // ── 1. Workforce Pulse (single StaffMembers scan also supplies display names) ──
        var wfResult = await LoadWorkforceMetricsAsync(todayDate, branchId, allowedBranchIds, ct);
        var workforce = wfResult.Workforce;
        var activeCount = workforce.ActiveCount;
        var activeStaffIdSet = wfResult.ActiveStaffIdSet;
        var allScopedStaffIdSet = wfResult.AllScopedStaffIdSet;
        var staffNameById = wfResult.StaffNameById;
        var scopedStaffIdsQuery = wfResult.ScopedStaffIdsQuery;
        var filterInMemoryByStaff = wfResult.FilterInMemoryByStaff;

        // ── 2. EmploymentContracts (single scan for expiring 30/60d + base salary coverage) ──
        var contractQuery = _context
            .EmploymentContracts.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.Status == EmploymentContractStatus.Active
                && (
                    (
                        c.EndDate.HasValue
                        && c.EndDate.Value.Date >= todayDate
                        && c.EndDate.Value.Date <= endRange60
                    ) || (c.BaseSalary.HasValue && c.BaseSalary.Value > 0)
                )
            );
        if (scopedStaffIdsQuery is not null)
            contractQuery = contractQuery.Where(c => scopedStaffIdsQuery.Contains(c.StaffMemberId));

        var contractRows =
            filterInMemoryByStaff && allScopedStaffIdSet.Count == 0
                ? []
                : await contractQuery
                    .Select(c => new
                    {
                        c.Id,
                        c.StaffMemberId,
                        c.ContractNumber,
                        ContractType = c.ContractType.ToString(),
                        c.EndDate,
                        HasBaseSalary = c.BaseSalary.HasValue && c.BaseSalary.Value > 0,
                    })
                    .ToListAsync(ct);

        var scopedContracts = filterInMemoryByStaff
            ? contractRows.Where(c => allScopedStaffIdSet.Contains(c.StaffMemberId)).ToList()
            : contractRows;
        var expiringRows = scopedContracts
            .Where(c =>
                c.EndDate.HasValue
                && c.EndDate.Value.Date >= todayDate
                && c.EndDate.Value.Date <= endRange60
            )
            .OrderBy(c => c.EndDate)
            .ToList();
        var expiringContractSummaries = expiringRows
            .Take(10)
            .Select(c => new ExpiringContractSummary(
                c.StaffMemberId,
                staffNameById.GetValueOrDefault(c.StaffMemberId, "Unknown Staff"),
                c.Id,
                c.ContractNumber,
                c.ContractType,
                DateOnly.FromDateTime(c.EndDate!.Value),
                (c.EndDate.Value.Date - todayDate).Days
            ))
            .ToList();
        var count30 = expiringRows.Count(c => c.EndDate!.Value.Date <= endRange30);
        var count60 = expiringRows.Count;

        // ── 3. LeaveRequests + LeaveTypes (single left-joined query for pending + today approved) ──
        var leaveQuery = _context
            .LeaveRequests.AsNoTracking()
            .Where(l =>
                !l.IsDeleted
                && (
                    l.Status == LeaveRequestStatus.Pending
                    || (
                        l.Status == LeaveRequestStatus.Approved
                        && l.StartDate <= asOfDate
                        && l.EndDate >= asOfDate
                    )
                )
            );
        if (scopedStaffIdsQuery is not null)
            leaveQuery = leaveQuery.Where(l => scopedStaffIdsQuery.Contains(l.StaffMemberId));

        var leaveRows =
            filterInMemoryByStaff && allScopedStaffIdSet.Count == 0
                ? []
                : await (
                    from l in leaveQuery
                    join t in _context.LeaveTypes.AsNoTracking()
                        on l.LeaveTypeId equals t.Id
                        into lt
                    from t in lt.DefaultIfEmpty()
                    select new
                    {
                        l.Id,
                        l.StaffMemberId,
                        l.Status,
                        l.StartDate,
                        l.EndDate,
                        l.TotalDays,
                        HasType = t != null,
                        LeaveTypeEn = t != null ? t.NameEn : null,
                        LeaveTypeAr = t != null ? t.NameAr : null,
                    }
                ).ToListAsync(ct);

        var scopedLeaves = filterInMemoryByStaff
            ? leaveRows.Where(l => allScopedStaffIdSet.Contains(l.StaffMemberId)).ToList()
            : leaveRows;
        var approvedLeaveCount = scopedLeaves.Count(l => l.Status == LeaveRequestStatus.Approved);
        var pendingLeaveSummaries = scopedLeaves
            .Where(l => l.Status == LeaveRequestStatus.Pending)
            .OrderBy(l => l.StartDate)
            .Take(10)
            .Select(l => new PendingLeaveSummary(
                l.Id,
                l.StaffMemberId,
                staffNameById.GetValueOrDefault(l.StaffMemberId, "Unknown Staff"),
                !l.HasType
                    ? "Leave"
                    : (
                        !string.IsNullOrEmpty(l.LeaveTypeEn)
                            ? l.LeaveTypeEn
                            : l.LeaveTypeAr ?? string.Empty
                    ),
                l.StartDate,
                l.EndDate,
                l.TotalDays
            ))
            .ToList();

        // ── 4. CompensationRecords (single scan for coverage + wage-basis totals) ──
        var compQuery = _context
            .CompensationRecords.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.IsActive
                && c.EffectiveFrom <= asOfDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
            );
        if (scopedStaffIdsQuery is not null)
            compQuery = compQuery.Where(c => scopedStaffIdsQuery.Contains(c.StaffMemberId));

        var compRows =
            filterInMemoryByStaff && allScopedStaffIdSet.Count == 0
                ? []
                : await compQuery
                    .Select(c => new
                    {
                        c.StaffMemberId,
                        c.WageBasis,
                        c.BaseRate,
                        c.Currency,
                    })
                    .ToListAsync(ct);

        var scopedComps = filterInMemoryByStaff
            ? compRows.Where(c => allScopedStaffIdSet.Contains(c.StaffMemberId)).ToList()
            : compRows;
        var coveredStaffIds = new HashSet<Guid>(
            scopedComps
                .Select(c => c.StaffMemberId)
                .Concat(scopedContracts.Where(c => c.HasBaseSalary).Select(c => c.StaffMemberId))
        );
        var unassignedCompensationCount = activeStaffIdSet.Count(id =>
            !coveredStaffIds.Contains(id)
        );

        var monthlyRecords = scopedComps.Where(c => c.WageBasis == WageBasis.Monthly).ToList();
        var compAssignedStaffIds = new HashSet<Guid>(scopedComps.Select(c => c.StaffMemberId));
        var unassignedCompHeadcount = Math.Max(0, activeCount - compAssignedStaffIds.Count);
        var compOverview = new CompensationOverviewCounts(
            monthlyRecords.Count,
            scopedComps.Count(c => c.WageBasis == WageBasis.Daily),
            scopedComps.Count(c => c.WageBasis == WageBasis.Hourly),
            unassignedCompHeadcount,
            monthlyRecords.Sum(c => c.BaseRate),
            scopedComps.FirstOrDefault()?.Currency ?? "EGP"
        );

        // ── 5. Attendance & Schedule Snapshot ──
        var attendanceCounts = await BuildAttendanceCountsAsync(
            asOfDate,
            branchId,
            allowedBranchIds,
            allowedBranchSet,
            scopedStaffIdsQuery,
            filterInMemoryByStaff,
            allScopedStaffIdSet,
            activeStaffIdSet,
            approvedLeaveCount,
            ct
        );

        return new HrmsOverviewRawData(
            workforce,
            expiringContractSummaries,
            count30,
            count60,
            pendingLeaveSummaries,
            unassignedCompensationCount,
            attendanceCounts,
            compOverview
        );
    }
}
