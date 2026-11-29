namespace Hrms.Application.DTOs;

public record ScheduleAwareDateBreakdownDto(
    DateOnly Date,
    DayOfWeek DayOfWeek,
    bool IsChargeableWorkingDay,
    bool IsRestDay,
    bool IsPublicHoliday,
    string? HolidayName,
    string? Notes
);

public record ScheduleAwareLeaveCalculationResult(
    int TotalChargeableDays,
    int TotalCalendarDays,
    int RestDaysCount,
    int PublicHolidaysCount,
    bool HasScheduleAssigned,
    string? ScheduleName,
    bool ReviewRequired,
    string? ReviewReason,
    List<ScheduleAwareDateBreakdownDto> Breakdowns
)
{
    public int WorkingDaysCount => TotalChargeableDays;
}

public record CalculateLeaveWorkingDaysRequest(
    string StaffMemberId,
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null
);
