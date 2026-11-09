using System.Globalization;
using AwesomeAssertions;
using Core.Domain.ReferenceData;

namespace Core.Domain.Tests.ReferenceData;

/// <summary>
/// Integrity of the vendored ISO 3166-1 catalog.
///
/// <para>
/// These tests exist because the data is generated from an upstream source that moves. A
/// regeneration that silently changed the membership rule -- picked up M49 groupings, or lost the
/// user-assigned filter -- would compile perfectly and ship a country list with continents in it.
/// So the tests pin the properties the derivation is supposed to guarantee, not merely that the
/// array is non-empty.
/// </para>
/// </summary>
public class Iso3166CatalogTests
{
    /// <summary>
    /// The exact count, not a range. ISO 3166-1 has assigned 249 codes and changes at most once
    /// every few years, so an exact assertion is a real signal: it fires when a country is added or
    /// withdrawn (both of which need a human decision about the option set), and it fires when the
    /// derivation rule breaks (which needs a fix). A range would hide the second case.
    /// </summary>
    [Fact]
    public void HasExactlyTheOfficiallyAssignedCount()
    {
        Iso3166.All.Should().HaveCount(249);
    }

    [Fact]
    public void HasNoDuplicateCodesOnAnyOfTheThreeAxes()
    {
        Iso3166.All.Select(c => c.Alpha2).Should().OnlyHaveUniqueItems();
        Iso3166.All.Select(c => c.Alpha3).Should().OnlyHaveUniqueItems();
        Iso3166.All.Select(c => c.Numeric).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EveryCodeMatchesItsOwnStandardsShape()
    {
        foreach (var c in Iso3166.All)
        {
            Iso3166
                .Alpha2Shape()
                .IsMatch(c.Alpha2)
                .Should()
                .BeTrue($"{c.Alpha2} is an alpha-2 code");
            Iso3166
                .Alpha3Shape()
                .IsMatch(c.Alpha3)
                .Should()
                .BeTrue($"{c.Alpha3} is an alpha-3 code");
            Iso3166
                .NumericShape()
                .IsMatch(c.Numeric)
                .Should()
                .BeTrue($"{c.Numeric} is a numeric code");
        }
    }

    [Fact]
    public void EveryCodeIsStoredUppercase()
    {
        // Not cosmetic. Keys are compared case-insensitively at every boundary, but the value that
        // ends up in an option-set item key and then in a stored custom-field value is this exact
        // string -- and a mixed-case country list would make two deployments disagree on what "eg"
        // versus "EG" looks like in an export.
        Iso3166.All.Should().OnlyContain(c => c.Alpha2 == c.Alpha2.ToUpperInvariant());
        Iso3166.All.Should().OnlyContain(c => c.Alpha3 == c.Alpha3.ToUpperInvariant());
    }

    [Fact]
    public void NumericCodesAreZeroPadded()
    {
        // CLDR emits "8" for Albania, not "008". Unpadded codes would sort and compare wrongly and
        // would not match the three-digit shape the standard defines.
        var afghanistan = Iso3166.ByAlpha2("AF");
        afghanistan!.Numeric.Should().Be("004");
        Iso3166.ByAlpha2("AL")!.Numeric.Should().Be("008");
    }

    [Fact]
    public void EveryRowHasBothLabels()
    {
        // The Arabic column is not decoration: OptionSetItem.LabelAr exists, this platform ships an
        // Arabic UI, and a country list that only spoke English would be the one platform list an
        // Arabic-language tenant could not read.
        Iso3166.All.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.NameEn));
        Iso3166.All.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.NameAr));
    }

    [Fact]
    public void EveryLabelFitsTheOptionSetItemColumn()
    {
        // OptionSetItemConfiguration caps LabelEn/LabelAr at 200, and FieldOption -- which these are
        // materialised into -- caps at the same. A longer label would truncate on materialisation.
        Iso3166.All.Should().OnlyContain(c => c.NameEn.Length <= 200);
        Iso3166.All.Should().OnlyContain(c => c.NameAr!.Length <= 200);
        // And the key column caps at 100, which two letters obviously clears -- asserted anyway
        // because the cap is what makes a key safe to copy verbatim into a FieldOption.
        Iso3166.All.Should().OnlyContain(c => c.Alpha2.Length <= 100);
    }

    /// <summary>
    /// The derivation's three filters, each pinned by the codes it is supposed to remove. A rule
    /// that silently stopped working would otherwise show up only as a slightly wrong count.
    /// </summary>
    [Theory]
    // M49 groupings -- "001" is the world, "150" is Europe. Present in the containment tree as
    // interior nodes; a leaf-only walk excludes them.
    [InlineData("001")]
    [InlineData("150")]
    // Exceptionally reserved: real alpha-2 codes with no ISO 3166-1 numeric assignment. UK is the
    // sharp one -- it is reserved for the United Kingdom, whose actual code is GB.
    [InlineData("UK")]
    [InlineData("EU")]
    [InlineData("IC")]
    [InlineData("EA")]
    [InlineData("AC")]
    [InlineData("TA")]
    [InlineData("DG")]
    [InlineData("CP")]
    // User-assigned ranges. XK is CLDR's own code for Kosovo, which ISO 3166-1 does not assign;
    // ZZ and AA are reserved for private use and will never be countries.
    [InlineData("XK")]
    [InlineData("ZZ")]
    [InlineData("AA")]
    [InlineData("QM")]
    // Withdrawn: assigned once, deleted from the standard. AN was the Netherlands Antilles.
    [InlineData("AN")]
    [InlineData("SU")]
    [InlineData("YU")]
    public void ExcludesCodesThatAreNotOfficiallyAssigned(string code)
    {
        Iso3166.IsAssignedAlpha2(code).Should().BeFalse();
    }

    [Theory]
    [InlineData("EG", "EGY", "818", "Egypt")]
    [InlineData("AE", "ARE", "784", "United Arab Emirates")]
    [InlineData("SA", "SAU", "682", "Saudi Arabia")]
    [InlineData("GB", "GBR", "826", "United Kingdom")]
    [InlineData("US", "USA", "840", "United States")]
    public void ResolvesTheCodesThisPlatformActuallyOperatesIn(
        string alpha2,
        string alpha3,
        string numeric,
        string nameEn
    )
    {
        var country = Iso3166.ByAlpha2(alpha2);

        country.Should().NotBeNull();
        country!.Alpha3.Should().Be(alpha3);
        country.Numeric.Should().Be(numeric);
        country.NameEn.Should().Be(nameEn);
        Iso3166.ByAlpha3(alpha3).Should().BeSameAs(country);
    }

    [Fact]
    public void LookupsAreCaseInsensitive()
    {
        // BCP 47 and ISO 3166 both treat codes case-insensitively, and a stored value that arrived
        // lowercase from a URL must still resolve.
        Iso3166.ByAlpha2("eg").Should().BeSameAs(Iso3166.ByAlpha2("EG"));
        Iso3166.ByAlpha3("egy").Should().BeSameAs(Iso3166.ByAlpha3("EGY"));
    }

    [Fact]
    public void ShapeAcceptsWhatMembershipRejects()
    {
        // THE POINT OF HAVING REAL DATA. "ZZ" passes every shape rule in this codebase and is not a
        // country. Anything validating a country by shape alone accepts it; anything validating by
        // membership does not. This test is the difference the vendoring bought.
        Iso3166.Alpha2Shape().IsMatch("ZZ").Should().BeTrue();
        Iso3166.IsAssignedAlpha2("ZZ").Should().BeFalse();
    }

    [Fact]
    public void MissingAndMalformedInputResolveToNothingRatherThanThrowing()
    {
        Iso3166.ByAlpha2(null).Should().BeNull();
        Iso3166.ByAlpha2("").Should().BeNull();
        Iso3166.ByAlpha2("EGY").Should().BeNull();
        Iso3166.ByAlpha3(null).Should().BeNull();
    }

    [Fact]
    public void TheCatalogCannotBeMutatedThroughItsPublicSurface()
    {
        // Exposed as a ReadOnlyCollection rather than the backing array, so a caller cannot swap a
        // row out from under every other consumer in the process.
        Iso3166.All.Should().NotBeAssignableTo<Iso3166Country[]>();
    }

    [Fact]
    public void ProvenanceIsRecordedAndParseable()
    {
        ReferenceDataProvenance.CldrRelease.Should().NotBeNullOrWhiteSpace();
        ReferenceDataProvenance.CldrJsonTag.Should().NotBeNullOrWhiteSpace();
        ReferenceDataProvenance.CldrLicence.Should().Be("Unicode-3.0");
        ReferenceDataProvenance.CldrStamp.Should().Contain(ReferenceDataProvenance.CldrJsonTag);

        // A date, not free text -- the IANA registry has no release number and versions itself by
        // this field, so it has to stay machine-comparable for a "did the revision move" check.
        DateOnly
            .TryParseExact(
                ReferenceDataProvenance.IanaSubtagRegistryFileDate,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _
            )
            .Should()
            .BeTrue();
    }
}
