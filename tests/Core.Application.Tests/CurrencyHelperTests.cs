using Core.Application.Helpers;
using FluentAssertions;

namespace Core.Application.Tests;

/// <summary>Verifies ISO 4217 minor-unit conversion used by payment gateways.</summary>
public sealed class CurrencyHelperTests
{
    [Theory]
    [InlineData("JPY", 0)]
    [InlineData("EGP", 2)]
    [InlineData("SAR", 2)]
    [InlineData("BHD", 3)]
    [InlineData("JOD", 3)]
    [InlineData("KWD", 3)]
    [InlineData("OMR", 3)]
    [InlineData("TND", 3)]
    public void GetMinorUnitDigits_ReturnsIsoPrecision(string currency, int expected)
    {
        CurrencyHelper.GetMinorUnitDigits(currency).Should().Be(expected);
    }

    [Theory]
    [InlineData(10.555, "EGP", 1056)]
    [InlineData(10.555, "KWD", 10555)]
    [InlineData(10.5, "JPY", 11)]
    public void ToSmallestUnit_UsesCurrencyPrecisionAndAwayFromZeroRounding(
        decimal amount,
        string currency,
        long expected)
    {
        CurrencyHelper.ToSmallestUnit(amount, currency).Should().Be(expected);
    }

    [Theory]
    [InlineData(1056, "EGP", 10.56)]
    [InlineData(10555, "KWD", 10.555)]
    [InlineData(11, "JPY", 11)]
    public void FromSmallestUnit_UsesCurrencyPrecision(
        long amount,
        string currency,
        decimal expected)
    {
        CurrencyHelper.FromSmallestUnit(amount, currency).Should().Be(expected);
    }

    [Fact]
    public void ToSmallestUnit_Overflow_ThrowsInsteadOfWrapping()
    {
        var act = () => CurrencyHelper.ToSmallestUnit(decimal.MaxValue, "EGP");

        act.Should().Throw<OverflowException>();
    }
}
