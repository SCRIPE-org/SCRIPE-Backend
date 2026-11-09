using AwesomeAssertions;
using Core.Domain.ReferenceData;

namespace Core.Domain.Tests.ReferenceData;

/// <summary>
/// Integrity of the vendored ISO 4217 catalog, plus the two things about it that are easy to get
/// wrong and expensive to get wrong: the numeric-code gap the licence decision left behind, and the
/// fact that CLDR's decimal digits are not ISO minor units.
/// </summary>
public class Iso4217CatalogTests
{
    /// <summary>
    /// A range, not an exact count -- unlike ISO 3166-1. Currencies are redenominated and withdrawn
    /// several times a decade (SLL to SLE, ZWL to ZWG, ANG to XCG all inside four years), so an
    /// exact assertion would fail on routine upstream churn and teach whoever hits it to edit the
    /// number rather than look. The range is tight enough to catch a broken derivation: the tender
    /// filter collapsing would admit the ~30 fund, metal and supranational codes and blow the upper
    /// bound; losing the region join would leave near zero.
    /// </summary>
    [Fact]
    public void HasAPlausibleNumberOfActiveCurrencies()
    {
        Iso4217.All.Should().HaveCountGreaterThan(140);
        Iso4217.All.Should().HaveCountLessThan(180);
    }

    [Fact]
    public void HasNoDuplicateCodes()
    {
        Iso4217.All.Select(c => c.Code).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryCodeMatchesTheStandardsShapeAndIsUppercase()
    {
        foreach (var c in Iso4217.All)
        {
            Iso4217.CodeShape().IsMatch(c.Code).Should().BeTrue($"{c.Code} is an ISO 4217 code");
            c.Code.Should().Be(c.Code.ToUpperInvariant());
        }
    }

    [Fact]
    public void EveryNumericCodePresentIsThreeDigitsAndUnique()
    {
        var numerics = Iso4217
            .All.Where(c => c.Numeric is not null)
            .Select(c => c.Numeric!)
            .ToList();

        numerics.Should().OnlyHaveUniqueItems();
        numerics.Should().OnlyContain(n => Iso4217.NumericShape().IsMatch(n));
    }

    /// <summary>
    /// The licence decision, pinned. The complete current numeric mapping exists only in the list
    /// SIX Group publishes, which grants no redistribution right, so it is not vendored -- and CLDR's
    /// redistributable mapping lags reality by exactly these four codes.
    ///
    /// <para>
    /// This test fails when CLDR catches up, which is the intended behaviour: the gap shrinking is a
    /// fact worth noticing, and the fix is to delete the code from this list, not to loosen the
    /// assertion.
    /// </para>
    /// </summary>
    [Fact]
    public void TheKnownNumericCodeGapIsExactlyTheFourCldrHasNotCaughtUpWith()
    {
        var missing = Iso4217
            .All.Where(c => c.Numeric is null)
            .Select(c => c.Code)
            .Order()
            .ToList();

        missing.Should().Equal("BYN", "SLE", "XCG", "ZWG");
    }

    /// <summary>
    /// <b>This is a warning, not a feature.</b> CLDR reports the digits a currency is normally
    /// formatted with, and deliberately departs from ISO 4217 wherever the minor unit has fallen out
    /// of use. IQD is the sharpest case: ISO assigns it three minor units and CLDR reports zero.
    /// Rounding an Iraqi price by this field truncates fils.
    ///
    /// <para>
    /// Pinned so that nobody reads <c>DisplayDigits</c>, sees sensible values for USD and KWD, and
    /// concludes it is an ISO minor-unit table. Monetary precision belongs to
    /// <c>CurrencyPrecision</c> and <c>CurrencyHelper</c>.
    /// </para>
    /// </summary>
    [Theory]
    [InlineData("IQD", 0, 3)]
    [InlineData("AFN", 0, 2)]
    [InlineData("ALL", 0, 2)]
    [InlineData("HUF", 0, 2)]
    [InlineData("PKR", 0, 2)]
    public void DisplayDigitsIsNotTheIsoMinorUnitAndTheDivergenceIsKnown(
        string code,
        int cldrDisplayDigits,
        int isoMinorUnit
    )
    {
        Iso4217.ByCode(code)!.DisplayDigits.Should().Be(cldrDisplayDigits);
        cldrDisplayDigits.Should().NotBe(isoMinorUnit);
    }

    [Theory]
    [InlineData("USD", 2)]
    [InlineData("EGP", 2)]
    [InlineData("KWD", 3)]
    [InlineData("BHD", 3)]
    [InlineData("JPY", 0)]
    public void DisplayDigitsAgreesWithIsoWhereTheMinorUnitIsStillInUse(string code, int digits)
    {
        // The control cases. Without them, the divergence test above would pass just as well against
        // a field that was always zero.
        Iso4217.ByCode(code)!.DisplayDigits.Should().Be(digits);
    }

    [Fact]
    public void DisplayDigitsIsAlwaysAPlausibleDecimalCount()
    {
        Iso4217.All.Should().OnlyContain(c => c.DisplayDigits >= 0 && c.DisplayDigits <= 4);
    }

    /// <summary>
    /// The trap this programme already walked into: a shape-valid three-letter string is accepted by
    /// every currency validator in this codebase today, and most of those strings are not currencies.
    /// </summary>
    [Theory]
    [InlineData("ZZZ")]
    [InlineData("AAA")]
    [InlineData("QQQ")]
    public void ShapeValidButUnassignedCodesAreNotMembers(string code)
    {
        Iso4217.CodeShape().IsMatch(code).Should().BeTrue();
        Iso4217.IsActive(code).Should().BeFalse();
    }

    /// <summary>
    /// Real ISO 4217 entries that must not be offered as a currency. XXX means "no currency", XTS is
    /// reserved for testing, XAU is gold, XDR is the IMF's unit of account, and CHE/CLF/USN are fund
    /// codes -- all valid codes, none of them something to price a booking in.
    /// </summary>
    [Theory]
    [InlineData("XXX")]
    [InlineData("XTS")]
    [InlineData("XAU")]
    [InlineData("XAG")]
    [InlineData("XDR")]
    [InlineData("CHE")]
    [InlineData("CLF")]
    [InlineData("USN")]
    [InlineData("UYW")]
    public void NonTenderAndPlaceholderCodesAreExcluded(string code)
    {
        Iso4217.IsActive(code).Should().BeFalse();
    }

    /// <summary>Withdrawn currencies, kept out by the end-date filter rather than a deny list.</summary>
    [Theory]
    [InlineData("DEM")]
    [InlineData("BYR")]
    [InlineData("SLL")]
    [InlineData("ZWL")]
    [InlineData("HRK")]
    [InlineData("MRO")]
    public void WithdrawnCurrenciesAreExcluded(string code)
    {
        Iso4217.IsActive(code).Should().BeFalse();
    }

    /// <summary>
    /// Every currency the platform bills in -- <c>Core.Domain.Enums.Currency</c>'s fifteen members --
    /// has to exist in the standard. A commercial list naming a currency the standard does not is a
    /// contradiction that would surface as a currency field that cannot store a plan's own price.
    /// </summary>
    [Fact]
    public void EverySupportedBillingCurrencyIsAnActiveIsoCurrency()
    {
        foreach (var name in Enum.GetNames<Core.Domain.Enums.Currency>())
        {
            Iso4217.IsActive(name).Should().BeTrue($"{name} is a billing currency");
        }
    }

    [Fact]
    public void EveryRowHasAnEnglishLabelThatFitsTheOptionSetItemColumn()
    {
        Iso4217.All.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.NameEn));
        Iso4217.All.Should().OnlyContain(c => c.NameEn.Length <= 200);
        Iso4217.All.Should().OnlyContain(c => c.NameAr == null || c.NameAr.Length <= 200);
    }

    [Fact]
    public void LookupIsCaseInsensitiveAndToleratesMissingInput()
    {
        Iso4217.ByCode("usd").Should().BeSameAs(Iso4217.ByCode("USD"));
        Iso4217.ByCode(null).Should().BeNull();
        Iso4217.ByCode("").Should().BeNull();
    }
}
