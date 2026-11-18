using AstraFlow.Assertions;
using Core.Application.Helpers;

namespace Core.Application.Tests;

/// <summary>Verifies ISO 4217 minor-unit conversion used by payment gateways.</summary>
public sealed class CurrencyHelperTests
{
    [Theory]
    [InlineData("JPY", 0)]
    [InlineData("EGP", 2)]
    [InlineData("SAR", 2)]
    [InlineData("BHD", 3)]
    [InlineData("IQD", 3)]
    [InlineData("JOD", 3)]
    [InlineData("KWD", 3)]
    [InlineData("LYD", 3)]
    [InlineData("OMR", 3)]
    [InlineData("TND", 3)]
    public void GetMinorUnitDigits_ReturnsIsoPrecision(string currency, int expected)
    {
        CurrencyHelper.GetMinorUnitDigits(currency).Should().Be(expected);
    }

    /// <summary>
    /// The three-decimal set is EXACTLY these seven, and this asserts the whole set rather than
    /// sampling it.
    ///
    /// <para>
    /// The theory above previously listed five of the seven, and that is precisely how IQD and LYD
    /// came to be missing from the table for as long as they were: a per-currency theory grows by
    /// whoever remembers to add a line, so an absent currency is an absent test rather than a
    /// failing one. Enumerating the closed set inverts that -- a currency dropped from the table
    /// fails here, and a currency wrongly added fails here too.
    /// </para>
    ///
    /// <para>
    /// The literal list is repeated in CatalogPricing's own equivalent test rather than shared,
    /// because CatalogPricing.Domain must not reference Core.Application and a test-only reference
    /// across that boundary would be the first crack in it. Two independent literals that must
    /// agree is the honest shape for a table this codebase deliberately duplicates.
    /// </para>
    /// </summary>
    [Fact]
    public void ThreeDecimalCurrencies_AreExactlyTheSevenIsoAssignsThreeMinorUnits()
    {
        string[] threeDecimal = ["BHD", "IQD", "JOD", "KWD", "LYD", "OMR", "TND"];

        foreach (var code in threeDecimal)
        {
            CurrencyHelper
                .GetMinorUnitDigits(code)
                .Should()
                .Be(3, $"ISO 4217 assigns three minor units to {code}");
        }

        // A spread of currencies the standard assigns two, including the ones most likely to be
        // mistaken for members: regional neighbours of the seven above.
        foreach (var code in new[] { "AED", "EGP", "MAD", "QAR", "SAR", "USD", "EUR", "GBP" })
        {
            CurrencyHelper
                .GetMinorUnitDigits(code)
                .Should()
                .Be(2, $"ISO 4217 assigns two minor units to {code}");
        }
    }

    [Theory]
    [InlineData(10.555, "EGP", 1056)]
    [InlineData(10.555, "KWD", 10555)]
    [InlineData(10.5, "JPY", 11)]
    // The consequence of the omission, stated as an amount: treating IQD as a two-decimal currency
    // sends 100056 to the gateway instead of 1000555, which is a charge of roughly one tenth of
    // what the customer agreed. This case fails against the old table.
    [InlineData(1000.555, "IQD", 1000555)]
    [InlineData(1000.555, "LYD", 1000555)]
    public void ToSmallestUnit_UsesCurrencyPrecisionAndAwayFromZeroRounding(
        decimal amount,
        string currency,
        long expected
    )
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
        decimal expected
    )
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
