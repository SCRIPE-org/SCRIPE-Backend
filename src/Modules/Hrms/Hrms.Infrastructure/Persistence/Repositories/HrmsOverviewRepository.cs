using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class HrmsOverviewRepository : IHrmsOverviewRepository
{
    private readonly HrmsDbContext _context;

    public HrmsOverviewRepository(HrmsDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Guid>?> GetDistinctStaffBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await _context
            .StaffMembers.AsNoTracking()
            .Where(s =>
                !s.IsDeleted && s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty
            )
            .Select(s => s.HomeBranchId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public Task<HrmsOverviewRawData> GetOverviewDataAsync(
        DateOnly asOfDate,
        Guid? branchId,
        CancellationToken ct = default
    ) => GetOverviewDataCoreAsync(asOfDate, branchId, allowedBranchIds: null, ct);

    public Task<HrmsOverviewRawData> GetOverviewDataByBranchesAsync(
        DateOnly asOfDate,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) => GetOverviewDataCoreAsync(asOfDate, branchId: null, allowedBranchIds, ct);

    private async Task<HrmsOverviewRawData> GetOverviewDataCoreAsync(
        DateOnly asOfDate,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        var today = asOfDate.ToDateTime(TimeOnly.MinValue);

        // ── 1. Workforce Pulse ────────────────────────────────────────────────
        var staffQuery = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);
        if (branchId.HasValue)
        {
            staffQuery = staffQuery.Where(s => s.HomeBranchId == branchId.Value);
        }
        else if (allowedBranchIds is not null)
        {
            staffQuery = staffQuery.Where(s =>
                s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
            );
        }

        var staffList = await staffQuery
            .Select(s => new
            {
                s.Id,
                s.IsActive,
                s.HireDate,
                s.EndDate,
                s.ProbationEndDate,
                s.ProbationOutcome,
                s.HomeBranchId,
                s.PrimaryDepartmentId,
            })
            .ToListAsync(ct);

        var totalHeadcount = staffList.Count;
        var activeCount = staffList.Count(s =>
            s.IsActive
            && (!s.EndDate.HasValue || s.EndDate.Value.Date > today.Date)
            && s.HireDate.Date <= today.Date
        );
        var probationCount = staffList.Count(s =>
            s.IsActive
            && s.ProbationEndDate.HasValue
            && s.ProbationEndDate.Value.Date >= today.Date
            && s.ProbationOutcome != "Passed"
        );
        var pendingStartCount = staffList.Count(s => s.IsActive && s.HireDate.Date > today.Date);
        var endedCount = staffList.Count(s =>
            !s.IsActive || (s.EndDate.HasValue && s.EndDate.Value.Date <= today.Date)
        );

        var branchCounts = staffList
            .Where(s => s.HomeBranchId.HasValue)
            .GroupBy(s => s.HomeBranchId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var departmentCounts = staffList
            .Where(s => s.PrimaryDepartmentId.HasValue)
            .GroupBy(s => s.PrimaryDepartmentId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var workforce = new WorkforceOverviewCounts(
            totalHeadcount,
            activeCount,
            probationCount,
            pendingStartCount,
            endedCount,
            branchCounts,
            departmentCounts
        );

        // ── 2. Attention Pulse: Expiring Contracts ───────────────────────────
        var endRange30 = today.AddDays(30);
        var endRange60 = today.AddDays(60);

        var contractsQuery = _context
            .EmploymentContracts.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.Status == EmploymentContractStatus.Active
                && c.EndDate.HasValue
                && c.EndDate.Value.Date >= today.Date
                && c.EndDate.Value.Date <= endRange60.Date
            );

        if (branchId.HasValue)
        {
            var branchStaffIds = staffList
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id)
                .ToList();
            contractsQuery = contractsQuery.Where(c => branchStaffIds.Contains(c.StaffMemberId));
        }
        else if (allowedBranchIds is not null)
        {
            var allowedStaffIds = staffList.Select(s => s.Id).ToList();
            contractsQuery = contractsQuery.Where(c => allowedStaffIds.Contains(c.StaffMemberId));
        }

        var rawExpiringContracts = await contractsQuery
            .OrderBy(c => c.EndDate)
            .Select(c => new
            {
                c.StaffMemberId,
                c.Id,
                c.ContractNumber,
                ContractType = c.ContractType.ToString(),
                EndDate = c.EndDate!.Value,
                DaysRemaining = (c.EndDate.Value.Date - today.Date).Days,
            })
            .ToListAsync(ct);

        var contractStaffIds = rawExpiringContracts
            .Select(c => c.StaffMemberId)
            .Distinct()
            .ToList();
        var staffNames = await _context
            .StaffMembers.AsNoTracking()
            .Where(s => !s.IsDeleted && contractStaffIds.Contains(s.Id))
            .ToDictionaryAsync(
                s => s.Id,
                s =>
                    !string.IsNullOrWhiteSpace(s.FullName)
                        ? s.FullName
                        : $"{s.FirstName} {s.LastName}".Trim(),
                ct
            );

        var expiringContractSummaries = rawExpiringContracts
            .Take(10)
            .Select(c => new ExpiringContractSummary(
                c.StaffMemberId,
                staffNames.TryGetValue(c.StaffMemberId, out var name) ? name : "Unknown Staff",
                c.Id,
                c.ContractNumber,
                c.ContractType,
                DateOnly.FromDateTime(c.EndDate),
                c.DaysRemaining
            ))
            .ToList();

        var count30 = rawExpiringContracts.Count(c => c.EndDate.Date <= endRange30.Date);
        var count60 = rawExpiringContracts.Count;

        // ── 3. Attention Pulse: Pending Leave Requests ────────────────────────
        var leaveQuery = _context
            .LeaveRequests.AsNoTracking()
            .Where(l => !l.IsDeleted && l.Status == LeaveRequestStatus.Pending);

        if (branchId.HasValue)
        {
            var branchStaffIds = staffList
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id)
                .ToList();
            leaveQuery = leaveQuery.Where(l => branchStaffIds.Contains(l.StaffMemberId));
        }
        else if (allowedBranchIds is not null)
        {
            var allowedStaffIds = staffList.Select(s => s.Id).ToList();
            leaveQuery = leaveQuery.Where(l => allowedStaffIds.Contains(l.StaffMemberId));
        }

        var rawPendingLeaves = await leaveQuery
            .OrderBy(l => l.StartDate)
            .Select(l => new
            {
                l.Id,
                l.StaffMemberId,
                l.LeaveTypeId,
                l.StartDate,
                l.EndDate,
                l.TotalDays,
            })
            .ToListAsync(ct);

        var leaveStaffIds = rawPendingLeaves.Select(l => l.StaffMemberId).Distinct().ToList();
        var leaveTypeIds = rawPendingLeaves.Select(l => l.LeaveTypeId).Distinct().ToList();

        var leaveStaffNames = await _context
            .StaffMembers.AsNoTracking()
            .Where(s => !s.IsDeleted && leaveStaffIds.Contains(s.Id))
            .ToDictionaryAsync(
                s => s.Id,
                s =>
                    !string.IsNullOrWhiteSpace(s.FullName)
                        ? s.FullName
                        : $"{s.FirstName} {s.LastName}".Trim(),
                ct
            );

        var leaveTypeNames = await _context
            .LeaveTypes.AsNoTracking()
            .Where(t => leaveTypeIds.Contains(t.Id))
            .ToDictionaryAsync(
                t => t.Id,
                t => !string.IsNullOrEmpty(t.NameEn) ? t.NameEn : t.NameAr,
                ct
            );

        var pendingLeaveSummaries = rawPendingLeaves
            .Take(10)
            .Select(l => new PendingLeaveSummary(
                l.Id,
                l.StaffMemberId,
                leaveStaffNames.TryGetValue(l.StaffMemberId, out var sName)
                    ? sName
                    : "Unknown Staff",
                leaveTypeNames.TryGetValue(l.LeaveTypeId, out var tName) ? tName : "Leave",
                l.StartDate,
                l.EndDate,
                l.TotalDays
            ))
            .ToList();

        // ── 4. Attention Pulse: Unassigned Compensation ───────────────────────
        var activeStaffIds = staffList
            .Where(s =>
                s.IsActive
                && (!s.EndDate.HasValue || s.EndDate.Value.Date > today.Date)
                && s.HireDate.Date <= today.Date
            )
            .Select(s => s.Id)
            .ToList();

        var staffWithCompRecords = await _context
            .CompensationRecords.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.IsActive
                && c.EffectiveFrom <= asOfDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
            )
            .Select(c => c.StaffMemberId)
            .Distinct()
            .ToListAsync(ct);

        var staffWithContractBase = await _context
            .EmploymentContracts.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.Status == EmploymentContractStatus.Active
                && c.BaseSalary.HasValue
                && c.BaseSalary.Value > 0
            )
            .Select(c => c.StaffMemberId)
            .Distinct()
            .ToListAsync(ct);

        var coveredStaffIds = new HashSet<Guid>(staffWithCompRecords.Concat(staffWithContractBase));
        var unassignedCompensationCount = activeStaffIds.Count(id => !coveredStaffIds.Contains(id));

        // ── 5. Attendance Snapshot ────────────────────────────────────────────
        var attQuery = _context
            .AttendanceRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.Date == asOfDate);

        if (branchId.HasValue)
        {
            var branchStaffIds = staffList
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id)
                .ToList();
            attQuery = attQuery.Where(r => branchStaffIds.Contains(r.StaffMemberId));
        }
        else if (allowedBranchIds is not null)
        {
            var allowedStaffIds = staffList.Select(s => s.Id).ToList();
            attQuery = attQuery.Where(r => allowedStaffIds.Contains(r.StaffMemberId));
        }

        var attList = await attQuery
            .Select(r => new
            {
                r.CheckInTime,
                r.LateMinutes,
                r.Status,
                r.IsConfirmedAbsence,
            })
            .ToListAsync(ct);

        var presentCount = attList.Count(r => r.CheckInTime.HasValue);
        var lateCount = attList.Count(r => r.LateMinutes > 0);
        var incompleteCount = attList.Count(r => r.Status == AttendanceStatus.Incomplete);
        var confirmedAbsentCount = attList.Count(r => r.IsConfirmedAbsence);

        var approvedLeaveQuery = _context
            .LeaveRequests.AsNoTracking()
            .Where(l =>
                !l.IsDeleted
                && l.Status == LeaveRequestStatus.Approved
                && l.StartDate <= asOfDate
                && l.EndDate >= asOfDate
            );

        if (branchId.HasValue)
        {
            var branchStaffIds = staffList
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id)
                .ToList();
            approvedLeaveQuery = approvedLeaveQuery.Where(l =>
                branchStaffIds.Contains(l.StaffMemberId)
            );
        }
        else if (allowedBranchIds is not null)
        {
            var allowedStaffIds = staffList.Select(s => s.Id).ToList();
            approvedLeaveQuery = approvedLeaveQuery.Where(l =>
                allowedStaffIds.Contains(l.StaffMemberId)
            );
        }

        var approvedLeaveCount = await approvedLeaveQuery.CountAsync(ct);

        // Schedule & Holiday Calculation for Target Precision
        var holiday = await _context
            .PublicHolidays.AsNoTracking()
            .Where(h =>
                !h.IsDeleted
                && h.IsActive
                && h.Date == asOfDate
                && (
                    !h.BranchId.HasValue
                    || (branchId.HasValue && h.BranchId.Value == branchId.Value)
                    || (allowedBranchIds != null && allowedBranchIds.Contains(h.BranchId.Value))
                )
            )
            .FirstOrDefaultAsync(ct);

        bool isHoliday = holiday != null;
        bool isWeekend =
            asOfDate.DayOfWeek == DayOfWeek.Friday || asOfDate.DayOfWeek == DayOfWeek.Saturday;
        string? nonWorkingReason = isHoliday
            ? (!string.IsNullOrWhiteSpace(holiday!.NameEn) ? holiday.NameEn : "Public Holiday")
            : (isWeekend ? "Weekly Rest Day (Weekend)" : null);

        int scheduledCount = 0;
        if (!isHoliday)
        {
            var scheduleAssignments = await _context
                .StaffScheduleAssignments.AsNoTracking()
                .Include(sa => sa.WorkSchedule)
                    .ThenInclude(ws => ws.Days)
                .Where(sa =>
                    !sa.IsDeleted
                    && activeStaffIds.Contains(sa.StaffMemberId)
                    && sa.EffectiveStartDate <= asOfDate
                    && (!sa.EffectiveEndDate.HasValue || sa.EffectiveEndDate.Value >= asOfDate)
                )
                .ToListAsync(ct);

            var staffWithExplicitSchedule = new HashSet<Guid>();
            foreach (var sa in scheduleAssignments)
            {
                staffWithExplicitSchedule.Add(sa.StaffMemberId);
                var day = sa.WorkSchedule?.Days?.FirstOrDefault(d =>
                    d.DayOfWeek == asOfDate.DayOfWeek
                );
                if (day != null && day.IsWorkingDay)
                {
                    scheduledCount++;
                }
            }

            // Fallback for staff on standard 5-day Sunday-Thursday schedule
            if (!isWeekend)
            {
                var unassignedCount = activeStaffIds.Count(id =>
                    !staffWithExplicitSchedule.Contains(id)
                );
                scheduledCount += unassignedCount;
            }
        }

        bool isNonWorkingDay = isHoliday || (isWeekend && scheduledCount == 0);
        bool hasRecordedData = attList.Count > 0;

        var attendanceCounts = new AttendanceOverviewCounts(
            asOfDate,
            scheduledCount,
            presentCount,
            lateCount,
            incompleteCount,
            confirmedAbsentCount,
            approvedLeaveCount,
            hasRecordedData,
            isNonWorkingDay,
            nonWorkingReason
        );

        // ── 6. Compensation Overview ──────────────────────────────────────────
        var activeCompRates = await _context
            .CompensationRecords.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.IsActive
                && c.EffectiveFrom <= asOfDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= asOfDate)
            )
            .Select(c => new
            {
                c.StaffMemberId,
                c.WageBasis,
                c.BaseRate,
                c.Currency,
            })
            .ToListAsync(ct);

        if (branchId.HasValue)
        {
            var branchStaffIds = staffList
                .Where(s => s.HomeBranchId == branchId.Value)
                .Select(s => s.Id)
                .ToHashSet();
            activeCompRates = activeCompRates
                .Where(c => branchStaffIds.Contains(c.StaffMemberId))
                .ToList();
        }
        else if (allowedBranchIds is not null)
        {
            var allowedStaffIds = staffList.Select(s => s.Id).ToHashSet();
            activeCompRates = activeCompRates
                .Where(c => allowedStaffIds.Contains(c.StaffMemberId))
                .ToList();
        }

        var monthlyRecords = activeCompRates.Where(c => c.WageBasis == WageBasis.Monthly).ToList();
        var dailyRecords = activeCompRates.Where(c => c.WageBasis == WageBasis.Daily).ToList();
        var hourlyRecords = activeCompRates.Where(c => c.WageBasis == WageBasis.Hourly).ToList();

        var totalMonthlyComparable = monthlyRecords.Sum(c => c.BaseRate);
        var currency = activeCompRates.FirstOrDefault()?.Currency ?? "EGP";

        var assignedStaffIds = new HashSet<Guid>(activeCompRates.Select(c => c.StaffMemberId));
        var unassignedHeadcount = activeCount - assignedStaffIds.Count;
        if (unassignedHeadcount < 0)
            unassignedHeadcount = 0;

        var compOverview = new CompensationOverviewCounts(
            monthlyRecords.Count,
            dailyRecords.Count,
            hourlyRecords.Count,
            unassignedHeadcount,
            totalMonthlyComparable,
            currency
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

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            departmentId,
            status,
            includeFullName: true,
            includeFirstName: true,
            includeLastName: true,
            includeEmployeeCode: true,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusFilteredAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId: null,
            allowedBranchIds,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusSortedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(
        List<WorkforceCensusRow> Items,
        int TotalCount
    )> GetWorkforceCensusCoreAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var query = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(s => s.HomeBranchId == branchId.Value);
        }
        else if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (new List<WorkforceCensusRow>(), 0);
            }

            query = query.Where(s =>
                s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
            );
        }

        if (departmentId.HasValue)
        {
            query = query.Where(s => s.PrimaryDepartmentId == departmentId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmed = search.Trim();
            query = query.Where(s =>
                (includeFullName && s.FullName != null && s.FullName.Contains(trimmed))
                || (includeFirstName && s.FirstName.Contains(trimmed))
                || (includeLastName && s.LastName.Contains(trimmed))
                || (includeEmployeeCode && s.EmployeeCode.Contains(trimmed))
            );
        }

        var today = DateTime.UtcNow.Date;
        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToLowerInvariant();
            if (normalizedStatus == "ended")
            {
                query = query.Where(s =>
                    !s.IsActive || (s.EndDate.HasValue && s.EndDate.Value.Date <= today)
                );
            }
            else if (normalizedStatus == "pendingstart")
            {
                query = query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                    && s.HireDate.Date > today
                );
            }
            else if (normalizedStatus == "active")
            {
                query = query.Where(s =>
                    s.IsActive
                    && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                    && s.HireDate.Date <= today
                );
            }
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<StaffMember> orderedCensus = SortCriteriaHelper.NormalizeKey(
            sortBy
        ) switch
        {
            "employeecode" => descending
                ? query.OrderByDescending(s => s.EmployeeCode)
                : query.OrderBy(s => s.EmployeeCode),
            "fullname" => descending
                ? query.OrderByDescending(s =>
                    !string.IsNullOrEmpty(s.FullName) ? s.FullName : s.FirstName + " " + s.LastName
                )
                : query.OrderBy(s =>
                    !string.IsNullOrEmpty(s.FullName) ? s.FullName : s.FirstName + " " + s.LastName
                ),
            "jobtitle" => descending
                ? query.OrderByDescending(s => s.JobTitle)
                : query.OrderBy(s => s.JobTitle),
            "hiredate" => descending
                ? query.OrderByDescending(s => s.HireDate)
                : query.OrderBy(s => s.HireDate),
            "status" => descending
                ? query.OrderByDescending(s =>
                    s.IsActive && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                        ? (s.HireDate.Date > today ? 1 : 0)
                        : 2
                )
                : query.OrderBy(s =>
                    s.IsActive && (!s.EndDate.HasValue || s.EndDate.Value.Date > today)
                        ? (s.HireDate.Date > today ? 1 : 0)
                        : 2
                ),
            _ => query.OrderBy(s => s.EmployeeCode),
        };

        var rows = await orderedCensus
            .ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.EmployeeCode,
                s.FirstName,
                s.LastName,
                s.FullName,
                s.JobTitle,
                s.JobGradeId,
                s.HomeBranchId,
                s.PrimaryDepartmentId,
                s.HireDate,
                s.EndDate,
                s.IsActive,
            })
            .ToListAsync(ct);

        var gradeIds = rows.Where(r => r.JobGradeId.HasValue)
            .Select(r => r.JobGradeId!.Value)
            .Distinct()
            .ToList();
        var gradeNames = await _context
            .JobGrades.AsNoTracking()
            .Where(g => !g.IsDeleted && gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Label, ct);

        var items = rows.Select(r =>
            {
                string computedStatus = "Active";
                if (!r.IsActive || (r.EndDate.HasValue && r.EndDate.Value.Date <= today))
                {
                    computedStatus = "Ended";
                }
                else if (r.HireDate.Date > today)
                {
                    computedStatus = "PendingStart";
                }

                return new WorkforceCensusRow(
                    r.Id,
                    r.EmployeeCode,
                    r.FirstName,
                    r.LastName,
                    r.JobTitle,
                    r.JobGradeId,
                    r.JobGradeId.HasValue
                    && gradeNames.TryGetValue(r.JobGradeId.Value, out var gName)
                        ? gName
                        : null,
                    r.HomeBranchId,
                    r.PrimaryDepartmentId,
                    r.HireDate,
                    computedStatus,
                    r.FullName
                );
            })
            .ToList();

        return (items, totalCount);
    }

    public Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId,
            allowedBranchIds: null,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(
        List<ExpiringContractRow> Items,
        int TotalCount
    )> GetExpiringContractsByBranchesAsync(
        int page,
        int pageSize,
        int daysAhead,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId: null,
            allowedBranchIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsSortedAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetExpiringContractsCoreAsync(
            page,
            pageSize,
            daysAhead,
            branchId,
            allowedBranchIds,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(
        List<ExpiringContractRow> Items,
        int TotalCount
    )> GetExpiringContractsCoreAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var today = DateTime.UtcNow.Date;
        var maxEndDate = today.AddDays(daysAhead);

        var query = _context
            .EmploymentContracts.AsNoTracking()
            .Where(c =>
                !c.IsDeleted
                && c.Status == EmploymentContractStatus.Active
                && c.EndDate.HasValue
                && c.EndDate.Value.Date >= today
                && c.EndDate.Value.Date <= maxEndDate
            );

        var staffLookupQuery = _context.StaffMembers.AsNoTracking().Where(s => !s.IsDeleted);
        if (branchId.HasValue)
        {
            staffLookupQuery = staffLookupQuery.Where(s => s.HomeBranchId == branchId.Value);
            var validStaffIds = await staffLookupQuery.Select(s => s.Id).ToListAsync(ct);
            query = query.Where(c => validStaffIds.Contains(c.StaffMemberId));
        }
        else if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (new List<ExpiringContractRow>(), 0);
            }

            staffLookupQuery = staffLookupQuery.Where(s =>
                s.HomeBranchId.HasValue && allowedBranchIds.Contains(s.HomeBranchId.Value)
            );
            var validStaffIds = await staffLookupQuery.Select(s => s.Id).ToListAsync(ct);
            query = query.Where(c => validStaffIds.Contains(c.StaffMemberId));
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<EmploymentContract> orderedContracts = SortCriteriaHelper.NormalizeKey(
            sortBy
        ) switch
        {
            "contractnumber" => descending
                ? query.OrderByDescending(c => c.ContractNumber)
                : query.OrderBy(c => c.ContractNumber),
            "staffname" => descending
                ? query.OrderByDescending(c =>
                    _context
                        .StaffMembers.Where(s => s.Id == c.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                )
                : query.OrderBy(c =>
                    _context
                        .StaffMembers.Where(s => s.Id == c.StaffMemberId)
                        .Select(s => s.FirstName + " " + s.LastName)
                        .FirstOrDefault()
                ),
            "contracttype" => descending
                ? query.OrderByDescending(c => c.ContractType)
                : query.OrderBy(c => c.ContractType),
            "startdate" => descending
                ? query.OrderByDescending(c => c.StartDate)
                : query.OrderBy(c => c.StartDate),
            "enddate" or "daysremaining" => descending
                ? query.OrderByDescending(c => c.EndDate)
                : query.OrderBy(c => c.EndDate),
            "status" => descending
                ? query.OrderByDescending(c => c.Status)
                : query.OrderBy(c => c.Status),
            _ => query.OrderBy(c => c.EndDate),
        };

        var rawContracts = await orderedContracts
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.ContractNumber,
                c.StaffMemberId,
                ContractType = c.ContractType.ToString(),
                c.StartDate,
                c.EndDate,
                Status = c.Status.ToString(),
            })
            .ToListAsync(ct);

        var staffIds = rawContracts.Select(c => c.StaffMemberId).Distinct().ToList();
        var staffInfo = await _context
            .StaffMembers.AsNoTracking()
            .Where(s => !s.IsDeleted && staffIds.Contains(s.Id))
            .ToDictionaryAsync(
                s => s.Id,
                s => new
                {
                    s.FirstName,
                    s.LastName,
                    s.HomeBranchId,
                },
                ct
            );

        var items = rawContracts
            .Select(c =>
            {
                staffInfo.TryGetValue(c.StaffMemberId, out var s);
                var fName = s?.FirstName ?? "Unknown";
                var lName = s?.LastName ?? "Staff";
                var bId = s?.HomeBranchId;
                var daysRemaining = c.EndDate.HasValue ? (c.EndDate.Value.Date - today).Days : 0;

                return new ExpiringContractRow(
                    c.Id,
                    c.ContractNumber,
                    c.StaffMemberId,
                    fName,
                    lName,
                    bId,
                    c.ContractType,
                    c.StartDate,
                    c.EndDate,
                    daysRemaining,
                    c.Status
                );
            })
            .ToList();

        return (items, totalCount);
    }
}
