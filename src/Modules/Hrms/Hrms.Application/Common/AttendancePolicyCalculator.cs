using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Common;

/// <summary>
/// Domain-level evaluator for attendance policies: lateness deviations, grace thresholds,
/// early departures, and recorded additional/overtime durations.
/// Keeps actual deviations and policy-based classifications cleanly distinct.
/// </summary>
public static class AttendancePolicyCalculator
{
    public static void ApplyPolicy(
        AttendanceRecord record,
        ShiftTemplate? shiftTemplate = null,
        WorkSchedule? workSchedule = null
    )
    {
        shiftTemplate ??= record.ShiftTemplate;
        workSchedule ??= record.WorkSchedule;

        // If explicitly confirmed absence, status remains Absent
        if (record.IsConfirmedAbsence)
        {
            record.Status = AttendanceStatus.Absent;
            record.TotalWorkedHours = 0;
            record.LateMinutes = 0;
            record.EarlyDepartureMinutes = 0;
            record.IsLateWithinGrace = false;
            record.IsLateExceedingGrace = false;
            record.IsEarlyDepartureWithinGrace = false;
            record.IsEarlyDepartureExceedingGrace = false;
            record.RecordedOvertimeMinutes = 0;
            return;
        }

        // 1. Calculate Worked Hours
        if (record.CheckInTime.HasValue && record.CheckOutTime.HasValue)
        {
            var diff = record.CheckOutTime.Value - record.CheckInTime.Value;
            var hours = diff.TotalHours > 0 ? (decimal)diff.TotalHours : 0m;
            record.TotalWorkedHours = Math.Round(hours, 2);
            record.Status = AttendanceStatus.Present;
        }
        else if (record.CheckInTime.HasValue || record.CheckOutTime.HasValue)
        {
            record.TotalWorkedHours = 0;
            record.Status = AttendanceStatus.Incomplete;
        }
        else
        {
            record.TotalWorkedHours = 0;
            record.Status = AttendanceStatus.Incomplete;
        }

        // 2. Resolve Scheduled Times, Grace Thresholds & Expected Duration
        TimeSpan? scheduledStart = null;
        TimeSpan? scheduledEnd = null;
        int graceLate = 15;
        int graceEarly = 15;
        decimal expectedDurationHours = 8.0m;
        bool isOvernight = false;
        bool isRestDay = false;

        if (shiftTemplate != null)
        {
            scheduledStart = shiftTemplate.StartTime;
            scheduledEnd = shiftTemplate.EndTime;
            graceLate = shiftTemplate.GraceLateMinutes;
            graceEarly = shiftTemplate.GraceEarlyDepartureMinutes;
            expectedDurationHours = shiftTemplate.DurationHours;
            isOvernight = shiftTemplate.IsOvernight;
        }
        else if (workSchedule != null)
        {
            graceLate = workSchedule.GraceLateMinutes;
            graceEarly = workSchedule.GraceEarlyDepartureMinutes;

            var dayOfWeek = record.Date.DayOfWeek;
            var dayConfig = workSchedule.Days?.FirstOrDefault(d => d.DayOfWeek == dayOfWeek);
            if (dayConfig != null)
            {
                isRestDay = !dayConfig.IsWorkingDay;
                if (dayConfig.IsWorkingDay)
                {
                    scheduledStart = dayConfig.StartTime;
                    scheduledEnd = dayConfig.EndTime;
                    expectedDurationHours = dayConfig.ExpectedHours;
                    isOvernight =
                        dayConfig.StartTime.HasValue
                        && dayConfig.EndTime.HasValue
                        && dayConfig.EndTime.Value < dayConfig.StartTime.Value;
                }
            }
        }

        // 3. Evaluate Lateness
        var localTz = ResolveRecordTimeZone(record.Timezone);
        if (record.CheckInTime.HasValue && scheduledStart.HasValue && !isRestDay)
        {
            var checkInLocal = ConvertToRecordLocal(record.CheckInTime.Value, localTz);
            var schedStartDto = new DateTimeOffset(
                record.Date.Year,
                record.Date.Month,
                record.Date.Day,
                scheduledStart.Value.Hours,
                scheduledStart.Value.Minutes,
                scheduledStart.Value.Seconds,
                checkInLocal.Offset
            );

            if (checkInLocal > schedStartDto)
            {
                var lateMins = (int)Math.Floor((checkInLocal - schedStartDto).TotalMinutes);
                record.LateMinutes = Math.Max(0, lateMins);
                record.IsLateWithinGrace =
                    record.LateMinutes > 0 && record.LateMinutes <= graceLate;
                record.IsLateExceedingGrace = record.LateMinutes > graceLate;
            }
            else
            {
                record.LateMinutes = 0;
                record.IsLateWithinGrace = false;
                record.IsLateExceedingGrace = false;
            }
        }
        else
        {
            record.LateMinutes = 0;
            record.IsLateWithinGrace = false;
            record.IsLateExceedingGrace = false;
        }

        // 4. Evaluate Early Departure
        if (record.CheckOutTime.HasValue && scheduledEnd.HasValue && !isRestDay)
        {
            var checkOutLocal = ConvertToRecordLocal(record.CheckOutTime.Value, localTz);
            var endDate = isOvernight ? record.Date.AddDays(1) : record.Date;
            var schedEndDto = new DateTimeOffset(
                endDate.Year,
                endDate.Month,
                endDate.Day,
                scheduledEnd.Value.Hours,
                scheduledEnd.Value.Minutes,
                scheduledEnd.Value.Seconds,
                checkOutLocal.Offset
            );

            if (checkOutLocal < schedEndDto)
            {
                var earlyMins = (int)Math.Floor((schedEndDto - checkOutLocal).TotalMinutes);
                record.EarlyDepartureMinutes = Math.Max(0, earlyMins);
                record.IsEarlyDepartureWithinGrace =
                    record.EarlyDepartureMinutes > 0 && record.EarlyDepartureMinutes <= graceEarly;
                record.IsEarlyDepartureExceedingGrace = record.EarlyDepartureMinutes > graceEarly;
            }
            else
            {
                record.EarlyDepartureMinutes = 0;
                record.IsEarlyDepartureWithinGrace = false;
                record.IsEarlyDepartureExceedingGrace = false;
            }
        }
        else
        {
            record.EarlyDepartureMinutes = 0;
            record.IsEarlyDepartureWithinGrace = false;
            record.IsEarlyDepartureExceedingGrace = false;
        }

        // 5. Evaluate Recorded Additional / Overtime
        if (record.TotalWorkedHours > 0)
        {
            if (isRestDay)
            {
                // Work on rest day is fully recorded as additional/overtime
                record.RecordedOvertimeMinutes = (int)Math.Round(record.TotalWorkedHours * 60m, 0);
            }
            else if (record.TotalWorkedHours > expectedDurationHours)
            {
                var overtimeHours = record.TotalWorkedHours - expectedDurationHours;
                record.RecordedOvertimeMinutes = (int)Math.Round(overtimeHours * 60m, 0);
            }
            else
            {
                record.RecordedOvertimeMinutes = 0;
            }
        }
        else
        {
            record.RecordedOvertimeMinutes = 0;
        }
    }

    private static TimeZoneInfo? ResolveRecordTimeZone(string? timezoneId)
    {
        if (
            string.IsNullOrWhiteSpace(timezoneId)
            || timezoneId.Trim().Equals("UTC", StringComparison.OrdinalIgnoreCase)
            || timezoneId.Trim().Equals("GMT", StringComparison.OrdinalIgnoreCase)
            || timezoneId.Trim().Equals("Z", StringComparison.OrdinalIgnoreCase)
        )
        {
            return null;
        }

        var trimmed = timezoneId.Trim();
        if (TimeZoneInfo.TryFindSystemTimeZoneById(trimmed, out var tz))
            return tz;
        if (
            TimeZoneInfo.TryConvertIanaIdToWindowsId(trimmed, out var winId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(winId, out tz)
        )
            return tz;
        if (
            TimeZoneInfo.TryConvertWindowsIdToIanaId(trimmed, out var ianaId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(ianaId, out tz)
        )
            return tz;

        return null;
    }

    private static DateTimeOffset ConvertToRecordLocal(DateTimeOffset instant, TimeZoneInfo? tz) =>
        tz is null ? instant : TimeZoneInfo.ConvertTime(instant, tz);
}
