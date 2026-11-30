using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Academy.Application.Services;

/// <summary>
/// Helper for formatting and validating structured weekly schedules for Training Groups.
/// Generates localized bilingual descriptions (English and Arabic) and validates time boundaries.
/// </summary>
public static class WeeklyScheduleFormatter
{
    private static readonly Dictionary<int, (string En, string Ar)> DaysMap = new()
    {
        { 0, ("Sunday", "الأحد") },
        { 1, ("Monday", "الإثنين") },
        { 2, ("Tuesday", "الثلاثاء") },
        { 3, ("Wednesday", "الأربعاء") },
        { 4, ("Thursday", "الخميس") },
        { 5, ("Friday", "الجمعة") },
        { 6, ("Saturday", "السبت") },
    };

    public static bool TryParseTime(string? timeStr, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(timeStr))
            return false;

        var trimmed = timeStr.Trim();
        if (
            TimeSpan.TryParseExact(trimmed, @"h\:mm", CultureInfo.InvariantCulture, out time)
            || TimeSpan.TryParseExact(trimmed, @"hh\:mm", CultureInfo.InvariantCulture, out time)
            || TimeSpan.TryParse(trimmed, CultureInfo.InvariantCulture, out time)
        )
        {
            return true;
        }

        return false;
    }

    public static bool IsValidTimeRange(
        string? startTime,
        string? endTime,
        out string validationError
    )
    {
        validationError = string.Empty;

        if (string.IsNullOrWhiteSpace(startTime))
        {
            validationError = "Start time is required.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(endTime))
        {
            validationError = "End time is required.";
            return false;
        }

        if (!TryParseTime(startTime, out var start))
        {
            validationError = $"Start time '{startTime}' is invalid. Expected HH:mm format.";
            return false;
        }

        if (!TryParseTime(endTime, out var end))
        {
            validationError = $"End time '{endTime}' is invalid. Expected HH:mm format.";
            return false;
        }

        if (end <= start)
        {
            validationError = "End time must be after start time.";
            return false;
        }

        return true;
    }

    public static string FormatEn(
        IEnumerable<int> daysOfWeek,
        string startTime,
        string endTime,
        string? timeZoneId = null
    )
    {
        var sortedDays = daysOfWeek
            .Distinct()
            .Where(DaysMap.ContainsKey)
            .OrderBy(d => d)
            .Select(d => DaysMap[d].En);

        var daysText = string.Join(", ", sortedDays);
        if (string.IsNullOrWhiteSpace(daysText))
            daysText = "Weekly";

        var timePart = $"{startTime.Trim()} - {endTime.Trim()}";
        return !string.IsNullOrWhiteSpace(timeZoneId)
            ? $"{daysText} {timePart} ({timeZoneId.Trim()})"
            : $"{daysText} {timePart}";
    }

    public static string FormatAr(
        IEnumerable<int> daysOfWeek,
        string startTime,
        string endTime,
        string? timeZoneId = null
    )
    {
        var sortedDays = daysOfWeek
            .Distinct()
            .Where(DaysMap.ContainsKey)
            .OrderBy(d => d)
            .Select(d => DaysMap[d].Ar);

        var daysText = string.Join("، ", sortedDays);
        if (string.IsNullOrWhiteSpace(daysText))
            daysText = "أسبوعياً";

        var timePart = $"{startTime.Trim()} - {endTime.Trim()}";
        return !string.IsNullOrWhiteSpace(timeZoneId)
            ? $"{daysText} {timePart} ({timeZoneId.Trim()})"
            : $"{daysText} {timePart}";
    }
}
