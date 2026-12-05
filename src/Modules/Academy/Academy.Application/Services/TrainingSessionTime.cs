namespace Academy.Application.Services;

/// <summary>Converts unambiguous UTC instants into the branch's effective local occurrence date.</summary>
public static class TrainingSessionTime
{
    public static TimeZoneInfo? ResolveZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 100)
            return null;

        var value = id.Trim();
        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(value, out var ianaId))
            value = ianaId;
        return TimeZoneInfo.TryFindSystemTimeZoneById(value, out var zone) ? zone : null;
    }

    public static DateOnly LocalDate(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, zone));
}
