using Venue.Domain.Availability;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Domain;

public sealed class AvailabilityWindowMatcherTests
{
    private static AvailabilityWindow Window(DayOfWeek day, int startHour, int endHour) =>
        new()
        {
            Id = Guid.NewGuid(),
            ResourceId = Guid.NewGuid(),
            AvailabilityCalendarId = Guid.NewGuid(),
            DayOfWeek = day,
            StartLocal = new TimeOnly(startHour, 0),
            EndLocal = new TimeOnly(endHour, 0),
        };

    [Fact]
    public void IsOpen_ShouldBeTrue_WhenTheSpanIsFullyInsideAWindowOnTheSameDay()
    {
        var result = AvailabilityWindowMatcher.IsOpen(
            [Window(DayOfWeek.Monday, 9, 17)],
            DayOfWeek.Monday,
            new TimeOnly(10, 0),
            new TimeOnly(11, 0)
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void IsOpen_ShouldBeFalse_WhenTheWindowIsOnADifferentDay()
    {
        var result = AvailabilityWindowMatcher.IsOpen(
            [Window(DayOfWeek.Tuesday, 9, 17)],
            DayOfWeek.Monday,
            new TimeOnly(10, 0),
            new TimeOnly(11, 0)
        );

        result.Should().BeFalse();
    }

    [Fact]
    public void IsOpen_ShouldBeFalse_WhenTheSpanOnlyPartiallyOverlapsTheWindow()
    {
        // Window is 09:00-17:00; requested span runs past close to 18:00 -- not fully covered.
        var result = AvailabilityWindowMatcher.IsOpen(
            [Window(DayOfWeek.Monday, 9, 17)],
            DayOfWeek.Monday,
            new TimeOnly(16, 0),
            new TimeOnly(18, 0)
        );

        result.Should().BeFalse();
    }

    [Fact]
    public void IsOpen_ShouldBeTrue_WhenTheSpanExactlyMatchesTheWindowBoundaries()
    {
        var result = AvailabilityWindowMatcher.IsOpen(
            [Window(DayOfWeek.Monday, 9, 17)],
            DayOfWeek.Monday,
            new TimeOnly(9, 0),
            new TimeOnly(17, 0)
        );

        result.Should().BeTrue();
    }

    [Fact]
    public void IsOpen_ShouldBeFalse_WhenNoWindowsAreGiven()
    {
        var result = AvailabilityWindowMatcher.IsOpen(
            [],
            DayOfWeek.Monday,
            new TimeOnly(9, 0),
            new TimeOnly(10, 0)
        );

        result.Should().BeFalse();
    }
}
