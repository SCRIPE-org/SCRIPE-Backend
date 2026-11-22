using AstraFlow.Assertions;
using Core.Domain.ReferenceData;

namespace Core.Domain.Tests.ReferenceData;

/// <summary>
/// Integrity of the vendored BCP 47 language-subtag catalog, and the boundary of what it claims to
/// be -- which matters more here than for the other two, because BCP 47 is a grammar and any list
/// drawn from it is a choice rather than a transcription.
/// </summary>
public class Bcp47CatalogTests
{
    /// <summary>
    /// A range. The registry gains language subtags regularly, but only in the three-letter space --
    /// the two-letter ISO 639-1 range has been closed to new assignments for years, so this count
    /// only moves when a subtag is deprecated. Bounds tight enough that admitting the three-letter
    /// subtags (~8,000) or losing the two-letter filter would fail immediately.
    /// </summary>
    [Fact]
    public void HasAPlausibleNumberOfTwoLetterSubtags()
    {
        Bcp47.AllLanguages.Should().HaveCountGreaterThan(170);
        Bcp47.AllLanguages.Should().HaveCountLessThan(200);
    }

    [Fact]
    public void HasNoDuplicateSubtags()
    {
        Bcp47.AllLanguages.Select(l => l.Subtag).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void EverySubtagIsExactlyTwoLowercaseLetters()
    {
        // Lowercase is the registry's own canonical form for a language subtag, and BCP 47 §2.1.1
        // recommends it. Two letters is the membership rule this catalog was built on -- a
        // three-letter subtag appearing here would mean the filter broke and the select got 8,000
        // rows longer.
        foreach (var l in Bcp47.AllLanguages)
        {
            l.Subtag.Should().HaveLength(2);
            l.Subtag.Should().Be(l.Subtag.ToLowerInvariant());
            Bcp47.LanguageSubtagShape().IsMatch(l.Subtag).Should().BeTrue();
        }
    }

    /// <summary>
    /// The six two-letter subtags the registry marks deprecated, each naming a replacement. Storing
    /// one would put a retired tag in a tenant's data that a downstream consumer is entitled to
    /// reject -- "iw" for Hebrew was replaced by "he" in 1989.
    /// </summary>
    [Theory]
    [InlineData("iw", "he")]
    [InlineData("in", "id")]
    [InlineData("ji", "yi")]
    [InlineData("jw", "jv")]
    [InlineData("mo", "ro")]
    [InlineData("bh", "bho")]
    public void DeprecatedSubtagsAreExcludedWhileTheirReplacementsAreNot(
        string deprecated,
        string replacement
    )
    {
        Bcp47.IsRegisteredLanguage(deprecated).Should().BeFalse();
        // "bho" is three letters, so it is legitimately outside this catalog -- the assertion is that
        // the deprecated subtag is gone, and that a two-letter replacement is present.
        if (replacement.Length == 2)
        {
            Bcp47.IsRegisteredLanguage(replacement).Should().BeTrue();
        }
    }

    [Theory]
    [InlineData("en", "English")]
    [InlineData("ar", "Arabic")]
    [InlineData("fr", "French")]
    public void ResolvesTheLanguagesThisPlatformActuallyShips(string subtag, string nameEn)
    {
        var language = Bcp47.BySubtag(subtag);

        language.Should().NotBeNull();
        language!.NameEn.Should().Be(nameEn);
        language.NameAr.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void MultiDescriptionSubtagsTakeTheConventionalFirstName()
    {
        // The registry lists "Spanish" then "Castilian" for es, and "Dutch" then "Flemish" for nl.
        // Concatenating them, or taking the last, would produce labels no user recognizes.
        Bcp47.BySubtag("es")!.NameEn.Should().Be("Spanish");
        Bcp47.BySubtag("nl")!.NameEn.Should().Be("Dutch");
    }

    [Fact]
    public void ScopeIsCarriedWhereTheRegistryStatesOne()
    {
        // Macrolanguages are real BCP 47 and stay in the list -- "ar" itself is one. The field is
        // carried so a caller can filter, not filtered here, because "languages a person speaks" and
        // "languages this platform is translated into" want different answers.
        Bcp47.BySubtag("ak")!.Scope.Should().Be("macrolanguage");
        Bcp47.BySubtag("en")!.Scope.Should().BeNull();
    }

    [Fact]
    public void EveryRowHasAnEnglishLabelThatFitsTheOptionSetItemColumn()
    {
        Bcp47.AllLanguages.Should().OnlyContain(l => !string.IsNullOrWhiteSpace(l.NameEn));
        Bcp47.AllLanguages.Should().OnlyContain(l => l.NameEn.Length <= 200);
        Bcp47.AllLanguages.Should().OnlyContain(l => l.NameAr == null || l.NameAr.Length <= 200);
    }

    [Fact]
    public void RegionQualifiedTagsAreNotMembers()
    {
        // Deliberate, and the reason the catalog is named after subtags rather than locales: "en-GB"
        // is a composition of two vendored halves, not a row in a list. Enumerating the cross product
        // would be 45,000 rows of mostly nonsense.
        Bcp47.IsRegisteredLanguage("en-GB").Should().BeFalse();
        Bcp47.IsRegisteredLanguage("ar-EG").Should().BeFalse();
        // Both halves are separately real, which is what makes the composition checkable.
        Bcp47.IsRegisteredLanguage("en").Should().BeTrue();
        Iso3166.IsAssignedAlpha2("GB").Should().BeTrue();
    }

    [Fact]
    public void ShapeAcceptsWhatMembershipRejects()
    {
        // The shape rule belongs to the standard and is wider than this catalog on purpose: "zzz" is
        // a well-formed primary-language subtag and is not registered.
        Bcp47.LanguageSubtagShape().IsMatch("zzz").Should().BeTrue();
        Bcp47.IsRegisteredLanguage("zzz").Should().BeFalse();
        Bcp47.LanguageSubtagShape().IsMatch("e").Should().BeFalse();
        Bcp47.LanguageSubtagShape().IsMatch("en-GB").Should().BeFalse();
    }

    [Fact]
    public void LookupIsCaseInsensitiveAndToleratesMissingInput()
    {
        // BCP 47 tags are case-insensitive even though the registry canonicalizes them.
        Bcp47.BySubtag("EN").Should().BeSameAs(Bcp47.BySubtag("en"));
        Bcp47.BySubtag(null).Should().BeNull();
        Bcp47.BySubtag("").Should().BeNull();
    }
}
