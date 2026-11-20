using AstraFlow.Assertions;
using Core.Application.Helpers;
using Core.Domain.Enums;

namespace API.IntegrationTests.Security;

/// <summary>
/// The billing currency is derived SERVER-SIDE from the detected country only — never from
/// client-submitted currency/region. These tests pin that deterministic mapping (and the
/// safe USD default), which is what makes currency-substitution tampering impossible: the
/// checkout saga calls <c>CountryCurrencyMap.Resolve(serverCountry)</c>, ignoring client input.
/// </summary>
public class CountryCurrencyMapTests
{
    [Theory]
    [InlineData("EG", Currency.EGP)]
    [InlineData("SA", Currency.SAR)]
    [InlineData("AE", Currency.AED)]
    [InlineData("GB", Currency.GBP)]
    [InlineData("DE", Currency.EUR)]
    [InlineData("JP", Currency.JPY)]
    public void Resolve_KnownCountries_MapToExpectedCurrency(string country, Currency expected)
    {
        CountryCurrencyMap.Resolve(country).Should().Be(expected);
    }

    [Theory]
    [InlineData("ZZ")] // unknown ISO code
    [InlineData("")]
    [InlineData(null)]
    public void Resolve_UnknownOrNull_DefaultsToUsd(string? country)
    {
        CountryCurrencyMap.Resolve(country).Should().Be(Currency.USD);
    }
}
