using AstraFlow.Assertions;
using Core.Domain.Utilities;
using Xunit;

namespace Core.Application.Tests.Domain;

/// <summary>
/// Unit tests for canonical calendar age calculations in <see cref="AgePolicy"/>.
/// </summary>
public sealed class AgePolicyTests
{
    [Fact]
    public void ExactAge_HandlesNull_MinValue_FutureDob_BirthdayBoundary_AndLeapYear()
    {
        var today = new DateOnly(2026, 6, 15);

        AgePolicy.ExactAge((DateOnly?)null, today).Should().BeNull();
        AgePolicy.ExactAge((DateOnly?)DateOnly.MinValue, today).Should().BeNull();
        AgePolicy.ExactAge(DateOnly.MinValue, today).Should().Be(0);
        AgePolicy.ExactAge(new DateOnly(2028, 1, 1), today).Should().Be(0);

        // Day before 18th birthday vs exact 18th birthday
        AgePolicy.ExactAge(new DateOnly(2008, 6, 16), today).Should().Be(17);
        AgePolicy.ExactAge(new DateOnly(2008, 6, 15), today).Should().Be(18);

        // Leap day birth (2008-02-29): AddYears(18) in 2026 yields 2026-02-28
        AgePolicy.ExactAge(new DateOnly(2008, 2, 27), new DateOnly(2026, 2, 28)).Should().Be(18);
        AgePolicy.ExactAge(new DateOnly(2008, 3, 1), new DateOnly(2026, 2, 28)).Should().Be(17);
    }

    [Fact]
    public void IsMinor_RespectsNull_MinValue_Default18_AndCustomAdultAge()
    {
        var today = new DateOnly(2026, 6, 15);

        AgePolicy.IsMinor((DateOnly?)null, today).Should().BeFalse();
        AgePolicy.IsMinor((DateOnly?)DateOnly.MinValue, today).Should().BeFalse();
        AgePolicy.IsMinor(DateOnly.MinValue, today).Should().BeFalse();

        AgePolicy.IsMinor(new DateOnly(2008, 6, 16), today).Should().BeTrue();
        AgePolicy.IsMinor(new DateOnly(2008, 6, 15), today).Should().BeFalse();

        // Configurable adult age threshold
        AgePolicy.IsMinor(new DateOnly(2007, 1, 1), today, adultAge: 21).Should().BeTrue();
        AgePolicy.IsMinor(new DateOnly(2005, 6, 15), today, adultAge: 21).Should().BeFalse();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AgePolicy.IsMinor(new DateOnly(2010, 1, 1), today, adultAge: 0)
        );
    }
}
