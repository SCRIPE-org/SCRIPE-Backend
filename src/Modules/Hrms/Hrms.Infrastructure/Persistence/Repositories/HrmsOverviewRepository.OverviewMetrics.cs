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
        var wfResult = await LoadWorkforceMetricsAsync(
            todayDate,
            branchId,
            allowedBranchIds,
            allowedBranchSet,
            ct
        );
        var workforce = wfResult.Workforce;
        var activeCount = workforce.ActiveCount;
        var activeStaffIdSet = wfResult.ActiveStaffIdSet;
        var staffNameById = wfResult.StaffNameById;
        var scopedStaffIds = wfResult.ScopedStaffIds;

        // ── 2. EmploymentContracts (single scan for expiring 30/60d + base salary coverage) ──
        var scopedContracts = await ExecuteStaffScopedQueryAsync(scopedStaffIds, batch =>
        {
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
            if (batch is not null)
                contractQuery = contractQuery.Where(c => batch.Contains(c.StaffMemberId));

            return contractQuery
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
        });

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

        // ── 3a. Approved Leave scalar count (zero LeaveTypes join / row materialization) ──
        var approvedLeaveCount = 0;
        if (scopedStaffIds is null)
        {
            approvedLeaveCount = await _context
                .LeaveRequests.AsNoTracking()
                .CountAsync(
                    l =>
                        !l.IsDeleted
                        && l.Status == LeaveRequestStatus.Approved
                        && l.StartDate <= asOfDate
                        && l.EndDate >= asOfDate,
                    ct
                );
        }
        else if (scopedStaffIds.Count > 0)
        {
            foreach (var batch in scopedStaffIds.Chunk(500))
            {
                approvedLeaveCount += await _context
                    .LeaveRequests.AsNoTracking()
                    .CountAsync(
                        l =>
                            !l.IsDeleted
                            && l.Status == LeaveRequestStatus.Approved
                            && l.StartDate <= asOfDate
                            && l.EndDate >= asOfDate
                            && batch.Contains(l.StaffMemberId),
                        ct
                    );
            }
        }

        // ── 3a. True total count of pending leave requests (avoid .Take(10) cap) ──
        var pendingLeaveTotalCount = 0;
        var pendingLeaveCountRows = await ExecuteStaffScopedQueryAsync(scopedStaffIds, batch =>
        {
            var countQuery = _context
                .LeaveRequests.AsNoTracking()
                .Where(l => !l.IsDeleted && l.Status == LeaveRequestStatus.Pending);
            if (batch is not null)
                countQuery = countQuery.Where(l => batch.Contains(l.StaffMemberId));

            return countQuery.Select(l => l.Id).ToListAsync(ct);
        });
        pendingLeaveTotalCount = pendingLeaveCountRows.Count;

        // ── 3b. Pending LeaveRequests + LeaveTypes (top 10 earliest left-joined projection) ──
        var pendingLeaveRows = await ExecuteStaffScopedQueryAsync(scopedStaffIds, batch =>
        {
            var pendingQuery = _context
                .LeaveRequests.AsNoTracking()
                .Where(l => !l.IsDeleted && l.Status == LeaveRequestStatus.Pending);
            if (batch is not null)
                pendingQuery = pendingQuery.Where(l => batch.Contains(l.StaffMemberId));

            return (
                from l in pendingQuery
                join t in _context.LeaveTypes.AsNoTracking() on l.LeaveTypeId equals t.Id into lt
                from t in lt.DefaultIfEmpty()
                orderby l.StartDate
                select new
                {
                    l.Id,
                    l.StaffMemberId,
                    l.StartDate,
                    l.EndDate,
                    l.TotalDays,
                    HasType = t != null,
                    LeaveTypeCode = t != null ? t.Code : null,
                    LeaveTypeEn = t != null ? t.NameEn : null,
                    LeaveTypeAr = t != null ? t.NameAr : null,
                }
            )
                .Take(10)
                .ToListAsync(ct);
        });

        var pendingLeaveSummaries = pendingLeaveRows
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
                l.TotalDays,
                l.HasType ? l.LeaveTypeAr : null,
                l.HasType ? l.LeaveTypeCode : null
            ))
            .ToList();

        // ── 4. CompensationRecords (single scan for coverage + wage-basis totals) ──
        var scopedComps = await ExecuteStaffScopedQueryAsync(scopedStaffIds, batch =>
        {
            var compQuery = _context
                .CompensationRecords.AsNoTracking()
                .Where(c =>
                    !c.IsDeleted
                    && c.IsActive
                    && c.EffectiveFrom <= asOfDate
                    && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
                );
            if (batch is not null)
                compQuery = compQuery.Where(c => batch.Contains(c.StaffMemberId));

            return compQuery
                .Select(c => new
                {
                    c.StaffMemberId,
                    c.WageBasis,
                    c.BaseRate,
                    c.Currency,
                })
                .ToListAsync(ct);
        });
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
            scopedStaffIds,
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
            compOverview,
            pendingLeaveTotalCount
        );
    }
}
