using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

/// <summary>
/// Attendance, public-holiday, schedule, and staff-projection helpers for <see cref="HrmsOverviewRepository"/>.
/// </summary>
public partial class HrmsOverviewRepository
{
    private async Task<AttendanceOverviewCounts> BuildAttendanceCountsAsync(
        DateOnly asOfDate,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        HashSet<Guid>? allowedBranchSet,
        IQueryable<Guid>? scopedStaffIdsQuery,
        bool filterInMemoryByStaff,
        HashSet<Guid> allScopedStaffIdSet,
        HashSet<Guid> activeStaffIdSet,
        int approvedLeaveCount,
        CancellationToken ct
    )
    {
        var attQuery = _context
            .AttendanceRecords.AsNoTracking()
            .Where(r => !r.IsDeleted && r.Date == asOfDate);
        if (scopedStaffIdsQuery is not null)
            attQuery = attQuery.Where(r => scopedStaffIdsQuery.Contains(r.StaffMemberId));

        var attList =
            filterInMemoryByStaff && allScopedStaffIdSet.Count == 0
                ? []
                : await attQuery
                    .Select(r => new
                    {
                        r.StaffMemberId,
                        r.CheckInTime,
                        r.LateMinutes,
                        r.Status,
                        r.IsConfirmedAbsence,
                    })
                    .ToListAsync(ct);
        var scopedAtt = filterInMemoryByStaff
            ? attList.Where(r => allScopedStaffIdSet.Contains(r.StaffMemberId)).ToList()
            : attList;

        var holidayCandidates = await _context
            .PublicHolidays.AsNoTracking()
            .Where(h =>
                !h.IsDeleted
                && h.IsActive
                && h.Date == asOfDate
                && (
                    !h.BranchId.HasValue
                    || (branchId.HasValue && h.BranchId.Value == branchId.Value)
                    || (
                        allowedBranchIds != null
                        && allowedBranchIds.Count <= 500
                        && allowedBranchIds.Contains(h.BranchId.Value)
                    )
                    || (allowedBranchIds != null && allowedBranchIds.Count > 500)
                )
            )
            .Select(h => new { h.BranchId, h.NameEn })
            .ToListAsync(ct);

        var holiday = holidayCandidates.FirstOrDefault(h =>
            !h.BranchId.HasValue
            || (branchId.HasValue && h.BranchId.Value == branchId.Value)
            || (allowedBranchSet != null && allowedBranchSet.Contains(h.BranchId.Value))
        );
        var isHoliday = holiday != null;
        var isWeekend =
            asOfDate.DayOfWeek == DayOfWeek.Friday || asOfDate.DayOfWeek == DayOfWeek.Saturday;
        var nonWorkingReason = isHoliday
            ? (!string.IsNullOrWhiteSpace(holiday!.NameEn) ? holiday.NameEn : "Public Holiday")
            : (isWeekend ? "Weekly Rest Day (Weekend)" : null);

        var scheduledCount = 0;
        if (!isHoliday && activeStaffIdSet.Count > 0)
        {
            var scheduleQuery = _context
                .StaffScheduleAssignments.AsNoTracking()
                .Where(sa =>
                    !sa.IsDeleted
                    && sa.EffectiveStartDate <= asOfDate
                    && (!sa.EffectiveEndDate.HasValue || sa.EffectiveEndDate.Value >= asOfDate)
                );
            if (scopedStaffIdsQuery is not null)
                scheduleQuery = scheduleQuery.Where(sa =>
                    scopedStaffIdsQuery.Contains(sa.StaffMemberId)
                );

            var scheduleAssignments = await scheduleQuery
                .Select(sa => new
                {
                    sa.StaffMemberId,
                    DayIsWorking = sa
                        .WorkSchedule.Days.Where(d => d.DayOfWeek == asOfDate.DayOfWeek)
                        .Select(d => (bool?)d.IsWorkingDay)
                        .FirstOrDefault(),
                })
                .ToListAsync(ct);

            var staffWithExplicitSchedule = new HashSet<Guid>();
            foreach (var sa in scheduleAssignments)
            {
                if (!activeStaffIdSet.Contains(sa.StaffMemberId))
                    continue;

                staffWithExplicitSchedule.Add(sa.StaffMemberId);
                if (sa.DayIsWorking == true)
                    scheduledCount++;
            }

            if (!isWeekend)
            {
                scheduledCount += activeStaffIdSet.Count(id =>
                    !staffWithExplicitSchedule.Contains(id)
                );
            }
        }

        return new AttendanceOverviewCounts(
            asOfDate,
            scheduledCount,
            scopedAtt.Count(r => r.CheckInTime.HasValue),
            scopedAtt.Count(r => r.LateMinutes > 0),
            scopedAtt.Count(r => r.Status == AttendanceStatus.Incomplete),
            scopedAtt.Count(r => r.IsConfirmedAbsence),
            approvedLeaveCount,
            scopedAtt.Count > 0,
            isHoliday || (isWeekend && scheduledCount == 0),
            nonWorkingReason
        );
    }
}
