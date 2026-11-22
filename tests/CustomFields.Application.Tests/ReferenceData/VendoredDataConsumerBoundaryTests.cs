using Core.Application.Helpers;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using CustomFields.Application.ValueTypes;

namespace CustomFields.Application.Tests.ReferenceData;

/// <summary>
/// Where the vendored reference data meets the country and currency lists this codebase already had.
///
/// <para>
/// <b>Why this file exists at all.</b> Having 249 real countries in the repository creates a specific
/// temptation: to widen every curated list that mentions a country, on the grounds that the data is
/// now available. Sometimes that is right and sometimes it is exactly the mistake this programme
/// already made once and corrected. These tests pin which is which, so the next person to look at a
/// seven-country postal-code list next to a 249-country catalog finds the reasoning rather than the
/// discrepancy.
/// </para>
/// </summary>
public class VendoredDataConsumerBoundaryTests
{
    /// <summary>
    /// The curated postal-code set is now checkable against a real standard, which it never was
    /// before. A typo'd or invented country code in it would have gone unnoticed.
    /// </summary>
    [Fact]
    public void EveryPostalCodeCountryIsARealIsoCountry()
    {
        foreach (var code in ValidatorPresets.SupportedPostalCodeCountries)
        {
            Iso3166
                .IsAssignedAlpha2(code)
                .Should()
                .BeTrue($"{code} is a postal-code preset country");
        }
    }

    /// <summary>
    /// <b>The Wave 2.5 correction, pinned.</b> The UAE has no national postal-code system, so the
    /// PostalCode validator dropped AE after implementation: validating nothing while implying to an
    /// admin that something was validated is worse than the option not existing.
    ///
    /// <para>
    /// AE is a fully assigned ISO 3166-1 country and one of this product's primary markets, so it
    /// appears in the vendored catalog and in the seeded country option set -- and must still not
    /// appear here. "We have the country data now" is not an argument for a postal-code pattern,
    /// because the missing thing was never the country code.
    /// </para>
    /// </summary>
    [Fact]
    public void TheUaeIsARealCountryAndStillHasNoPostalCodePreset()
    {
        Iso3166.IsAssignedAlpha2("AE").Should().BeTrue();
        Iso3166.ByAlpha2("AE")!.NameEn.Should().Be("United Arab Emirates");

        ValidatorPresets.SupportedPostalCodeCountries.Should().NotContain("AE");
    }

    /// <summary>
    /// The postal-code set stays a deliberate seven, not "every country we have data for". Widening
    /// it means writing and sourcing a pattern per country, which is a per-country research task --
    /// the country list was never the blocker.
    /// </summary>
    [Fact]
    public void ThePostalCodeSetIsStillTheCuratedSevenRatherThanTheWholeCatalog()
    {
        ValidatorPresets.SupportedPostalCodeCountries.Should().HaveCount(7);
        ValidatorPresets.SupportedPostalCodeCountries.Count.Should().BeLessThan(Iso3166.All.Count);
    }

    /// <summary>
    /// <c>CountryCurrencyMap</c> is a signup-UX hint with a USD fallback, not a country registry --
    /// its own doc comment says so, and <c>ValidatorPresets</c> explicitly warns against repurposing
    /// it. Pinned here because the fallback is silent: a caller using it to ask "is this a country"
    /// gets USD for "ZZ" and no indication that the question was not answered.
    /// </summary>
    [Fact]
    public void TheCountryCurrencyHintFallsBackSilentlyAndIsNotACountryRegistry()
    {
        Iso3166.IsAssignedAlpha2("ZZ").Should().BeFalse();
        CountryCurrencyMap.Resolve("ZZ").Should().Be(Currency.USD);
        CountryCurrencyMap.Resolve(null).Should().Be(Currency.USD);

        // The real mappings still resolve, so the fallback is not masking a broken map.
        CountryCurrencyMap.Resolve("EG").Should().Be(Currency.EGP);
        CountryCurrencyMap.Resolve("AE").Should().Be(Currency.AED);
    }

    /// <summary>
    /// Every country the currency hint knows about is a real ISO country, and every currency it can
    /// return is an active ISO currency. Two lists that were previously unverifiable against
    /// anything.
    /// </summary>
    [Fact]
    public void EveryCurrencyTheHintCanReturnIsAnActiveIsoCurrency()
    {
        foreach (var currency in Enum.GetValues<Currency>())
        {
            Iso4217.IsActive(currency.ToString()).Should().BeTrue();
        }
    }
}
