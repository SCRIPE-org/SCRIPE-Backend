using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Scheduling;

/// <summary>
/// A validated IANA-timezone-scoped local/UTC converter. Browser-local time is never
/// business truth — only a <see cref="TimeZoneContext"/> built from the venue/site's
/// configured timezone id converts an operator's local wall-clock entry to UTC.
/// </summary>
public sealed class TimeZoneContext
{
    private readonly TimeZoneInfo _zone;

    private TimeZoneContext(string timeZoneId, TimeZoneInfo zone)
    {
        TimeZoneId = timeZoneId;
        _zone = zone;
    }

    public string TimeZoneId { get; }

    /// <summary>Validates <paramref name="timeZoneId"/> against the system's IANA timezone database.</summary>
    public static Result<TimeZoneContext> Create(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return Error.Validation(ErrorCodes.InvalidTimezone, "A timezone id is required.");
        }

        try
        {
            var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return Result.Success(new TimeZoneContext(timeZoneId, zone));
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return Error.Validation(
                ErrorCodes.InvalidTimezone,
                $"'{timeZoneId}' is not a recognized IANA timezone id.");
        }
    }

    /// <summary>
    /// Converts a local wall-clock reading to UTC. The <see cref="DateTime.Kind"/> of
    /// <paramref name="local"/> is ignored; only the wall-clock value is used.
    /// </summary>
    /// <remarks>
    /// Ambiguous times (DST fall-back, when a wall-clock reading occurs twice) resolve to
    /// the earlier of the two valid UTC instants. Nonexistent times (DST spring-forward,
    /// when a wall-clock reading is skipped) fail with <see cref="ErrorCodes.NonexistentLocalTime"/>.
    /// </remarks>
    public Result<DateTime> ToUtc(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        if (_zone.IsInvalidTime(unspecified))
        {
            return Error.Validation(
                ErrorCodes.NonexistentLocalTime,
                $"{local:yyyy-MM-dd HH:mm} does not exist in '{TimeZoneId}' (DST spring-forward gap).");
        }

        if (_zone.IsAmbiguousTime(unspecified))
        {
            // Two UTC offsets are valid for this wall-clock reading (DST fall-back). The
            // earlier UTC instant corresponds to the larger (less negative) offset, i.e.
            // the offset still in effect just before the clocks fell back.
            var offsets = _zone.GetAmbiguousTimeOffsets(unspecified);
            var earlierOffset = offsets.Max();
            return DateTime.SpecifyKind(unspecified - earlierOffset, DateTimeKind.Utc);
        }

        var converted = TimeZoneInfo.ConvertTimeToUtc(unspecified, _zone);
        return DateTime.SpecifyKind(converted, DateTimeKind.Utc);
    }

    /// <summary>Converts a UTC instant to this timezone's local wall-clock reading.</summary>
    public DateTime ToLocal(DateTime utc)
    {
        if (utc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("utc must be DateTimeKind.Utc.", nameof(utc));
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, _zone);
        return DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
    }
}
