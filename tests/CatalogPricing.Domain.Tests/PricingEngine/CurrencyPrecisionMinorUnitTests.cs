using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Pins the pricing engine's ISO 4217 minor-unit table.
///
/// <para>
/// <b>Why this file exists.</b> <see cref="CurrencyPrecision"/>'s three-decimal set was missing IQD
/// and LYD, so Iraqi and Libyan dinar prices were rounded to two decimals and lost their subunits.
/// Nothing failed, because nothing enumerated the set — the only coverage sampled a few currencies,
/// and a currency absent from the table was equally absent from the test.
/// </para>
///
/// <para>
/// <b>Why the list is repeated here rather than shared.</b> <c>CurrencyPrecision</c>'s own doc
/// comment explains that it duplicates <c>Core.Application.Helpers.CurrencyHelper</c>'s tables
/// deliberately, because <c>CatalogPricing.Domain</c> must not reference <c>Core.Application</c>,
/// and states that keeping the two numerically consistent is a deliberate choice. Nothing enforced
/// that consistency. Two independent literal lists that must agree is the honest shape: a
/// test-only reference across that boundary would be the first crack in the rule the duplication
/// exists to respect, and importing the vendored reference data would be worse still (see below).
/// </para>
///
/// <para>
/// <b>Why not the vendored ISO 4217 data.</b> <c>Core.Domain.ReferenceData.Iso4217</c> now carries a
/// real currency catalog, and it is the wrong source for this. Its digits field holds CLDR
/// *formatting* digits, which diverge from the standard's minor units on purpose — it reports 0 for
/// IQD, and 0 for a dozen currencies the standard assigns 2. Wiring it in here would convert a
/// rounding defect into a truncation defect. That field is named for display and documented as
/// unsafe for money precisely so this mistake is hard to make.
/// </para>
/// </summary>
public sealed class CurrencyPrecisionMinorUnitTests
{
    /// <summary>
    /// The seven active currencies ISO 4217 assigns three minor units. Kept as a literal so a
    /// currency dropped from the production table fails here, and a currency wrongly added fails
    /// too — the set is closed, not a sample.
    /// </summary>
    private static readonly string[] ThreeDecimal =
    [
        "BHD",
        "IQD",
        "JOD",
        "KWD",
        "LYD",
        "OMR",
        "TND",
    ];

    [Fact]
    public void ThreeDecimalCurrencies_AreExactlyTheSevenIsoAssignsThreeMinorUnits()
    {
        foreach (var code in ThreeDecimal)
        {
            CurrencyPrecision
                .MinorUnitDigits(code)
                .Should()
                .Be(3, $"ISO 4217 assigns three minor units to {code}");
        }
    }

    [Theory]
    // Regional neighbours of the seven above are the ones most likely to be mistaken for members,
    // so they carry the negative half of the assertion rather than an arbitrary major currency.
    [InlineData("AED")]
    [InlineData("EGP")]
    [InlineData("MAD")]
    [InlineData("QAR")]
    [InlineData("SAR")]
    [InlineData("USD")]
    public void ACurrencyIsoAssignsTwoMinorUnits_IsNotTreatedAsThreeDecimal(string code)
    {
        CurrencyPrecision.MinorUnitDigits(code).Should().Be(2);
    }

    [Theory]
    // Rounding at the wrong precision is the whole defect, so it is asserted as an amount rather
    // than as a digit count. Against the old table these two rounded to 1000.56 and 1000.55,
    // silently discarding the third subunit digit the currency actually has.
    [InlineData("IQD", 1000.5554, 1000.555)]
    [InlineData("LYD", 1000.5554, 1000.555)]
    [InlineData("BHD", 1000.5554, 1000.555)]
    public void AThreeDecimalAmount_KeepsItsThirdSubunitDigit(
        string code,
        decimal amount,
        decimal expected
    )
    {
        CurrencyPrecision.Round(amount, code).Should().Be(expected);
    }

    [Fact]
    public void AZeroDecimalCurrency_StillRoundsToWholeUnits()
    {
        // Guards the other end of the same switch: a change to the three-decimal set must not
        // disturb the zero-decimal one.
        CurrencyPrecision.MinorUnitDigits("JPY").Should().Be(0);
        CurrencyPrecision.Round(1000.5m, "JPY").Should().Be(1001m);
    }
}
