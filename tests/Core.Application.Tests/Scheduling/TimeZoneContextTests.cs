using AstraFlow.Assertions;
using Core.Application.Localization;
using Core.Application.Scheduling;
using Xunit;

namespace Core.Application.Tests.Scheduling;

public sealed class TimeZoneContextTests
{
    private const string DstZoneId = "America/New_York";

    [Fact]
    public void Create_RejectsNullOrWhitespace()
    {
        TimeZoneContext.Create(null).IsSuccess.Should().BeFalse();
        TimeZoneContext.Create("").IsSuccess.Should().BeFalse();
        TimeZoneContext.Create("   ").IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Create_RejectsUnknownTimezoneId()
    {
        var result = TimeZoneContext.Create("Not/A_Real_Zone");

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidTimezone);
    }

    [Fact]
    public void Create_AcceptsValidIanaId()
    {
        var result = TimeZoneContext.Create(DstZoneId);

        result.IsSuccess.Should().BeTrue();
        result.Value.TimeZoneId.Should().Be(DstZoneId);
    }

    [Fact]
    public void ToUtc_ThenToLocal_RoundTripsForAnUnambiguousInstant()
    {
        var context = TimeZoneContext.Create(DstZoneId).Value;
        // Mid-July is unambiguously in daylight time for America/New_York.
        var local = new DateTime(2026, 7, 15, 14, 30, 0, DateTimeKind.Unspecified);

        var utcResult = context.ToUtc(local);

        utcResult.IsSuccess.Should().BeTrue();
        utcResult.Value.Kind.Should().Be(DateTimeKind.Utc);

        var roundTripped = context.ToLocal(utcResult.Value);
        roundTripped.Should().Be(local);
    }

    [Fact]
    public void ToUtc_NonexistentSpringForwardLocalTime_FailsWithTypedValidationError()
    {
        var zoneInfo = TimeZoneInfo.FindSystemTimeZoneById(DstZoneId);
        var nonexistent = FindLocalTime(zoneInfo, 2026, zoneInfo.IsInvalidTime);
        var context = TimeZoneContext.Create(DstZoneId).Value;

        var result = context.ToUtc(nonexistent);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NonexistentLocalTime);
    }

    [Fact]
    public void ToUtc_AmbiguousFallBackLocalTime_ResolvesToTheEarlierUtcInstant()
    {
        var zoneInfo = TimeZoneInfo.FindSystemTimeZoneById(DstZoneId);
        var ambiguous = FindLocalTime(zoneInfo, 2026, zoneInfo.IsAmbiguousTime);
        var context = TimeZoneContext.Create(DstZoneId).Value;

        var offsets = zoneInfo.GetAmbiguousTimeOffsets(
            DateTime.SpecifyKind(ambiguous, DateTimeKind.Unspecified)
        );
        var earlierUtc = DateTime.SpecifyKind(
            DateTime.SpecifyKind(ambiguous, DateTimeKind.Unspecified) - offsets.Max(),
            DateTimeKind.Utc
        );
        var laterUtc = DateTime.SpecifyKind(
            DateTime.SpecifyKind(ambiguous, DateTimeKind.Unspecified) - offsets.Min(),
            DateTimeKind.Utc
        );

        var result = context.ToUtc(ambiguous);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(earlierUtc);
        result.Value.Should().BeBefore(laterUtc);
    }

    [Fact]
    public void ToUtcStartOfLocalDate_CairoDstStart_UsesTheFirstValidLocalInstant()
    {
        const string cairoZoneId = "Africa/Cairo";
        var zone = TimeZoneInfo.FindSystemTimeZoneById(cairoZoneId);
        var date = FindDateWithInvalidMidnight(zone, 2026);
        var context = TimeZoneContext.Create(cairoZoneId).Value;
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var firstValidLocal = FindFirstValidLocalMinute(zone, date);

        context.ToUtc(midnight).IsSuccess.Should().BeFalse();

        var result = context.ToUtcStartOfLocalDate(date);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(context.ToUtc(firstValidLocal).Value);
        context.ToLocal(result.Value).Should().Be(firstValidLocal);
    }

    [Fact]
    public void ToUtcStartOfLocalDate_CairoDstEnd_PreservesTheFullFallBackDay()
    {
        const string cairoZoneId = "Africa/Cairo";
        var zone = TimeZoneInfo.FindSystemTimeZoneById(cairoZoneId);
        var date = FindDateWithAmbiguousLocalTime(zone, 2026);
        var context = TimeZoneContext.Create(cairoZoneId).Value;

        var start = context.ToUtcStartOfLocalDate(date);
        var end = context.ToUtcStartOfLocalDate(date.AddDays(1));

        start.IsSuccess.Should().BeTrue();
        end.IsSuccess.Should().BeTrue();
        end.Value.Subtract(start.Value).Should().Be(TimeSpan.FromHours(25));
    }

    [Fact]
    public void ToLocal_RejectsNonUtcInput()
    {
        var context = TimeZoneContext.Create(DstZoneId).Value;
        var notUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local);

        var act = () => context.ToLocal(notUtc);

        act.Should().Throw<ArgumentException>().WithParameterName("utc");
    }

    /// <summary>Brute-force ground truth: scan every hour of <paramref name="year"/> for a
    /// local time matching <paramref name="predicate"/>, instead of hand-deriving the
    /// zone's DST transition dates (which can be wrong and would make the test as
    /// unreliable as the code it verifies).</summary>
    private static DateTime FindLocalTime(
        TimeZoneInfo zone,
        int year,
        Func<DateTime, bool> predicate
    )
    {
        for (var day = new DateTime(year, 1, 1); day.Year == year; day = day.AddDays(1))
        {
            for (var hour = 0; hour < 24; hour++)
            {
                var candidate = new DateTime(
                    day.Year,
                    day.Month,
                    day.Day,
                    hour,
                    30,
                    0,
                    DateTimeKind.Unspecified
                );
                if (predicate(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidOperationException(
            $"No matching local time found for {zone.Id} in {year}."
        );
    }

    private static DateOnly FindDateWithInvalidMidnight(TimeZoneInfo zone, int year)
    {
        for (var day = new DateOnly(year, 1, 1); day.Year == year; day = day.AddDays(1))
        {
            if (zone.IsInvalidTime(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified)))
            {
                return day;
            }
        }

        throw new InvalidOperationException($"No invalid midnight found for {zone.Id} in {year}.");
    }

    private static DateOnly FindDateWithAmbiguousLocalTime(TimeZoneInfo zone, int year)
    {
        var ambiguous = FindLocalTime(zone, year, zone.IsAmbiguousTime);
        return DateOnly.FromDateTime(ambiguous);
    }

    private static DateTime FindFirstValidLocalMinute(TimeZoneInfo zone, DateOnly date)
    {
        var candidate = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        for (var minute = 0; minute < 24 * 60; minute++, candidate = candidate.AddMinutes(1))
        {
            if (!zone.IsInvalidTime(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"No valid local minute found for {zone.Id} on {date:yyyy-MM-dd}."
        );
    }
}
