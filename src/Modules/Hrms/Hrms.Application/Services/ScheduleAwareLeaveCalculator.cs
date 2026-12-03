using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

public class ScheduleAwareLeaveCalculator : IScheduleAwareLeaveCalculator
{
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo;
    private readonly IPublicHolidayRepository _publicHolidayRepo;

    public ScheduleAwareLeaveCalculator(
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IStaffShiftAssignmentRepository shiftAssignmentRepo,
        IPublicHolidayRepository publicHolidayRepo
    )
    {
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftAssignmentRepo = shiftAssignmentRepo;
        _publicHolidayRepo = publicHolidayRepo;
    }

    public async Task<ScheduleAwareLeaveCalculationResult> CalculateChargeableDaysAsync(
        Guid staffMemberId,
        DateOnly startDate,
        DateOnly endDate,
        Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        if (startDate > endDate)
        {
            return new ScheduleAwareLeaveCalculationResult(
                TotalChargeableDays: 0,
                TotalCalendarDays: 0,
                RestDaysCount: 0,
                PublicHolidaysCount: 0,
                HasScheduleAssigned: false,
                ScheduleName: null,
                ReviewRequired: true,
                ReviewReason: "Start date must be on or before end date.",
                Breakdowns: new List<ScheduleAwareDateBreakdownDto>()
            );
        }

        int totalCalendarDays = (endDate.DayNumber - startDate.DayNumber) + 1;

        // Fetch schedules, shifts, and public holidays sequentially on the scoped DbContext
        var scheduleAssignments = await _scheduleAssignmentRepo.GetByStaffMemberIdAsync(
            staffMemberId,
            ct
        );
        var shiftAssignments = await _shiftAssignmentRepo.GetByStaffMemberAndDateRangeAsync(
            staffMemberId,
            startDate,
            endDate,
            ct
        );
        var holidays = await _publicHolidayRepo.GetByDateRangeAsync(
            startDate,
            endDate,
            branchId,
            ct
        );

        var breakdowns = new List<ScheduleAwareDateBreakdownDto>();
        bool hasAnyScheduleOrShift = scheduleAssignments.Count > 0 || shiftAssignments.Count > 0;
        string? activeScheduleName = scheduleAssignments.FirstOrDefault()?.WorkSchedule?.Name;

        if (!hasAnyScheduleOrShift)
        {
            // Employee has no assigned schedule — do not guess; flag review required
            for (var d = startDate; d <= endDate; d = d.AddDays(1))
            {
                var holiday = holidays.FirstOrDefault(h =>
                    h.Date == d && (!h.BranchId.HasValue || h.BranchId == branchId)
                );
                bool isHoliday = holiday != null;

                breakdowns.Add(
                    new ScheduleAwareDateBreakdownDto(
                        Date: d,
                        DayOfWeek: d.DayOfWeek,
                        IsChargeableWorkingDay: false,
                        IsRestDay: false,
                        IsPublicHoliday: isHoliday,
                        HolidayName: holiday?.NameEn,
                        Notes: isHoliday
                            ? $"Public Holiday: {holiday?.NameEn}. No work schedule assigned."
                            : "No assigned work schedule. Manual review required."
                    )
                );
            }

            return new ScheduleAwareLeaveCalculationResult(
                TotalChargeableDays: 0,
                TotalCalendarDays: totalCalendarDays,
                RestDaysCount: 0,
                PublicHolidaysCount: holidays.Count,
                HasScheduleAssigned: false,
                ScheduleName: null,
                ReviewRequired: true,
                ReviewReason: "No active work schedule assigned to employee. Chargeable days require manual verification.",
                Breakdowns: breakdowns
            );
        }

        for (var d = startDate; d <= endDate; d = d.AddDays(1))
        {
            // 1. Check for specific dated shift override
            var shift = shiftAssignments.FirstOrDefault(s => s.Date == d);
            bool isScheduledWorkingDay = false;
            string? scheduleSource = null;

            if (shift != null)
            {
                // If duration is greater than 0 or template duration > 0, it is a working day
                decimal duration = shift.ShiftTemplate?.DurationHours ?? 0m;
                if (shift.CustomStartTime.HasValue && shift.CustomEndTime.HasValue)
                {
                    var diff = shift.CustomEndTime.Value - shift.CustomStartTime.Value;
                    duration = (decimal)diff.TotalHours;
                    if (duration < 0)
                        duration += 24m; // Overnight shift
                }

                isScheduledWorkingDay = duration > 0;
                scheduleSource = $"Shift Override: {shift.ShiftTemplate?.Name ?? "Custom Shift"}";
            }
            else
            {
                // 2. Fall back to primary weekly schedule
                var primarySched = scheduleAssignments
                    .Where(a =>
                        a.IsPrimary
                        && a.EffectiveStartDate <= d
                        && (!a.EffectiveEndDate.HasValue || a.EffectiveEndDate.Value >= d)
                    )
                    .OrderByDescending(a => a.EffectiveStartDate)
                    .FirstOrDefault();

                if (primarySched?.WorkSchedule?.Days != null)
                {
                    var dayConfig = primarySched.WorkSchedule.Days.FirstOrDefault(day =>
                        day.DayOfWeek == d.DayOfWeek
                    );
                    isScheduledWorkingDay = dayConfig != null && dayConfig.IsWorkingDay;
                    scheduleSource = isScheduledWorkingDay
                        ? $"Schedule: {primarySched.WorkSchedule.Name} (Working Day)"
                        : $"Schedule: {primarySched.WorkSchedule.Name} (Rest Day)";
                }
                else
                {
                    // No schedule covering this specific date
                    isScheduledWorkingDay = false;
                    scheduleSource = "No schedule active for this specific date";
                }
            }

            // 3. Check public holidays
            var holiday = holidays.FirstOrDefault(h =>
                h.Date == d && (!h.BranchId.HasValue || h.BranchId == branchId)
            );
            bool isHoliday = holiday != null;

            // 4. Chargeable rule:
            // Must be a scheduled working day AND NOT a public holiday
            bool isChargeable = isScheduledWorkingDay && !isHoliday;
            bool isRestDay = !isScheduledWorkingDay;

            string notes;
            if (isHoliday)
            {
                notes = $"Public Holiday: {holiday!.NameEn} (Non-chargeable)";
            }
            else if (isRestDay)
            {
                notes = $"Weekly Rest Day ({scheduleSource})";
            }
            else
            {
                notes = $"Working Day ({scheduleSource})";
            }

            breakdowns.Add(
                new ScheduleAwareDateBreakdownDto(
                    Date: d,
                    DayOfWeek: d.DayOfWeek,
                    IsChargeableWorkingDay: isChargeable,
                    IsRestDay: isRestDay,
                    IsPublicHoliday: isHoliday,
                    HolidayName: holiday?.NameEn,
                    Notes: notes
                )
            );
        }

        int totalChargeable = breakdowns.Count(b => b.IsChargeableWorkingDay);
        int restDaysCount = breakdowns.Count(b => b.IsRestDay);
        int holidaysCount = breakdowns.Count(b => b.IsPublicHoliday);

        return new ScheduleAwareLeaveCalculationResult(
            TotalChargeableDays: totalChargeable,
            TotalCalendarDays: totalCalendarDays,
            RestDaysCount: restDaysCount,
            PublicHolidaysCount: holidaysCount,
            HasScheduleAssigned: true,
            ScheduleName: activeScheduleName,
            ReviewRequired: false,
            ReviewReason: null,
            Breakdowns: breakdowns
        );
    }
}
