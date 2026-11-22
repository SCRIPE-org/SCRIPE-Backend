using AstraFlow.Assertions;
using Core.Domain.Primitives;
using Xunit;

namespace Core.Domain.Tests;

public sealed class TimeIntervalTests
{
    private static DateTime Utc(int year, int month, int day, int hour = 0, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Constructor_RejectsNonUtcStart()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local);
        var end = Utc(2026, 1, 1, 1, 0);

        var act = () => new TimeInterval(start, end);

        act.Should().Throw<ArgumentException>().WithParameterName("startUtc");
    }

    [Fact]
    public void Constructor_RejectsNonUtcEnd()
    {
        var start = Utc(2026, 1, 1, 0, 0);
        var end = new DateTime(2026, 1, 1, 1, 0, 0, DateTimeKind.Unspecified);

        var act = () => new TimeInterval(start, end);

        act.Should().Throw<ArgumentException>().WithParameterName("endUtc");
    }

    [Fact]
    public void Constructor_RejectsEndAtOrBeforeStart()
    {
        var start = Utc(2026, 1, 1, 10, 0);

        var actEqual = () => new TimeInterval(start, start);
        var actBefore = () => new TimeInterval(start, start.AddMinutes(-1));

        actEqual.Should().Throw<ArgumentException>();
        actBefore.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Overlaps_TouchingIntervals_DoNotOverlap()
    {
        var first = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));
        var second = new TimeInterval(Utc(2026, 1, 1, 10, 0), Utc(2026, 1, 1, 11, 0));

        first.Overlaps(second).Should().BeFalse();
        second.Overlaps(first).Should().BeFalse();
    }

    [Fact]
    public void Overlaps_TrueWhenIntervalsShareAnyInstant()
    {
        var first = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 30));
        var second = new TimeInterval(Utc(2026, 1, 1, 10, 0), Utc(2026, 1, 1, 11, 0));

        first.Overlaps(second).Should().BeTrue();
        second.Overlaps(first).Should().BeTrue();
    }

    [Fact]
    public void Overlaps_FalseWhenDisjoint()
    {
        var first = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));
        var second = new TimeInterval(Utc(2026, 1, 1, 11, 0), Utc(2026, 1, 1, 12, 0));

        first.Overlaps(second).Should().BeFalse();
    }

    [Fact]
    public void Overlaps_OneIntervalFullyInsideAnother_Overlaps()
    {
        var outer = new TimeInterval(Utc(2026, 1, 1, 8, 0), Utc(2026, 1, 1, 12, 0));
        var inner = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));

        outer.Overlaps(inner).Should().BeTrue();
        inner.Overlaps(outer).Should().BeTrue();
    }

    [Fact]
    public void Expand_AddsSetupAndCleanupBuffers()
    {
        var interval = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));

        var expanded = interval.Expand(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30));

        expanded.StartUtc.Should().Be(Utc(2026, 1, 1, 8, 45));
        expanded.EndUtc.Should().Be(Utc(2026, 1, 1, 10, 30));
    }

    [Fact]
    public void Expand_RejectsNegativeBuffers()
    {
        var interval = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));

        var act = () => interval.Expand(TimeSpan.FromMinutes(-1), TimeSpan.Zero);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CrossMidnight_OverlapAndDuration_ComputeCorrectlyAcrossTheDayBoundary()
    {
        // 23:00 on Jan 1 -> 01:00 on Jan 2. A UTC interval needs no special handling
        // for the calendar-day boundary; it is just two ordered instants.
        var overnight = new TimeInterval(Utc(2026, 1, 1, 23, 0), Utc(2026, 1, 2, 1, 0));
        var earlyNextDay = new TimeInterval(Utc(2026, 1, 2, 0, 30), Utc(2026, 1, 2, 2, 0));

        overnight.Duration.Should().Be(TimeSpan.FromHours(2));
        overnight.Overlaps(earlyNextDay).Should().BeTrue();
        overnight.Contains(Utc(2026, 1, 2, 0, 0)).Should().BeTrue();
        overnight.Contains(Utc(2026, 1, 1, 22, 59)).Should().BeFalse();
    }

    [Fact]
    public void Contains_IsHalfOpen()
    {
        var interval = new TimeInterval(Utc(2026, 1, 1, 9, 0), Utc(2026, 1, 1, 10, 0));

        interval.Contains(Utc(2026, 1, 1, 9, 0)).Should().BeTrue();
        interval.Contains(Utc(2026, 1, 1, 10, 0)).Should().BeFalse();
    }
}
