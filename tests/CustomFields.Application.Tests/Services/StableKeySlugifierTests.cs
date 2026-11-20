using CustomFields.Application.Helpers;

namespace CustomFields.Application.Tests.Services;

/// <summary>
/// The stable-key slugifier — Wave 6 row 6.5's backfill.
///
/// WHAT THESE TESTS ARE ACTUALLY PROTECTING
/// ----------------------------------------
/// The output feeds a UNIQUE index and is matched against by a re-import, so the requirement is
/// <b>determinism</b>, not prettiness: the same input must always produce the same key, on every
/// provider and in every environment, and a re-run must not change an already-assigned one. Every
/// test below is a facet of that.
///
/// The grammar is not decorative either — it is the same
/// <c>^[a-z][a-z0-9_]*$</c> the create request enforces, because a backfilled key and a hand-authored
/// one land in the same column and are compared with each other.
/// </summary>
public sealed partial class StableKeySlugifierTests
{
    private const string Seed = "0123456789abcdef";

    private static bool MatchesGrammar(string value) => MyRegex().IsMatch(value);

    // ── The grammar ─────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Contact Details", "contact_details")]
    [InlineData("contact details", "contact_details")]
    [InlineData("CONTACT DETAILS", "contact_details")]
    [InlineData("Contact  --  Details", "contact_details")]
    [InlineData("  Contact Details  ", "contact_details")]
    [InlineData("Contact-Details", "contact_details")]
    [InlineData("Contact/Details", "contact_details")]
    [InlineData("Contact.Details", "contact_details")]
    public void ALabel_ShouldSlugifyPredictably(string label, string expected)
    {
        StableKeySlugifier.Slugify(label, Seed).Should().Be(expected);
    }

    [Theory]
    [InlineData("Contact Details")]
    [InlineData("2026 Season")]
    [InlineData("!!!")]
    [InlineData("...---...")]
    [InlineData("جهات الاتصال")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("a")]
    public void EveryResult_ShouldSatisfyTheCreateRequestGrammar(string? label)
    {
        // The single most important property. A backfilled key that the create request would have
        // rejected is a key an admin can never re-enter, and a re-import would then create a duplicate
        // rather than matching.
        var slug = StableKeySlugifier.Slugify(label, Seed);

        MatchesGrammar(slug).Should().BeTrue($"'{slug}' must match ^[a-z][a-z0-9_]*$");
    }

    [Fact]
    public void ALabelStartingWithADigit_ShouldBePrefixed()
    {
        // "2026 Season" is an entirely ordinary group name, and the grammar requires a leading letter.
        StableKeySlugifier.Slugify("2026 Season", Seed).Should().Be("g_2026_season");
    }

    [Theory]
    [InlineData("!!!")]
    [InlineData("...")]
    [InlineData("   ")]
    [InlineData("")]
    [InlineData(null)]
    public void AnUnusableLabel_ShouldFallBackToTheSeed(string? label)
    {
        // An empty key cannot go in a required unique column, so something has to be produced -- and
        // it has to be seeded per row, or two unusable labels in one scope would collide.
        var slug = StableKeySlugifier.Slugify(label, Seed);

        slug.Should().StartWith("group");
        slug.Should().Contain(Seed);
    }

    [Fact]
    public void ANonLatinLabel_ShouldFallBack_NotBeTransliterated()
    {
        // Deliberate. A guessed romanisation becomes a permanent, immutable key that reads as though
        // someone chose it; a fallback reads as what it is and can be corrected by recreating the
        // group. Getting this wrong is not recoverable, so it is not guessed.
        var slug = StableKeySlugifier.Slugify("جهات الاتصال", Seed);

        slug.Should().StartWith("group");
        MatchesGrammar(slug).Should().BeTrue();
    }

    [Fact]
    public void AMixedScriptLabel_ShouldKeepTheLatinPart()
    {
        // Partial usability is still usability -- "Contact جهات" gives a better key than a fallback.
        StableKeySlugifier.Slugify("Contact جهات", Seed).Should().Be("contact");
    }

    // ── Determinism ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void TheSameLabel_ShouldAlwaysProduceTheSameKey()
    {
        // The whole premise. Called twice rather than reasoned about, because a hidden dependency on
        // culture, time or hash seed would show here and nowhere else.
        var first = StableKeySlugifier.Slugify("Contact Details", Seed);
        var second = StableKeySlugifier.Slugify("Contact Details", Seed);

        first.Should().Be(second);
    }

    [Fact]
    public void LowercasingShouldBeCultureInvariant()
    {
        // The Turkish dotless-i is the classic case: a culture-sensitive ToLower maps 'I' to 'ı',
        // which is not an ASCII letter and would be dropped -- so the same label would produce
        // different keys on two machines with different locales.
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(
                "tr-TR"
            );

            StableKeySlugifier.Slugify("ID Number", Seed).Should().Be("id_number");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    // ── Length ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void AnOverLongLabel_ShouldBeTruncatedToTheColumnLength()
    {
        var slug = StableKeySlugifier.Slugify(new string('a', 250), Seed);

        slug.Length.Should().Be(StableKeySlugifier.MaxLength);
        MatchesGrammar(slug).Should().BeTrue();
    }

    [Fact]
    public void TruncationShouldNotLeaveATrailingUnderscore()
    {
        // Cosmetic on its own, but a trailing underscore on a truncated key makes two different long
        // labels far more likely to collide on the same prefix, which then needs a suffix as well.
        var label = new string('a', 99) + " bbbb";
        var slug = StableKeySlugifier.Slugify(label, Seed);

        slug.Should().NotEndWith("_");
    }

    // ── Collision handling ──────────────────────────────────────────────────────────────────────

    [Fact]
    public void AFreeKey_ShouldBeReturnedUnchanged()
    {
        StableKeySlugifier
            .MakeUnique("contact_details", new HashSet<string>(StringComparer.Ordinal))
            .Should()
            .Be("contact_details");
    }

    [Fact]
    public void ATakenKey_ShouldGetANumericSuffix()
    {
        // Duplicate labels are legal today and almost certainly exist, so the collision rule must
        // require no human decision.
        var taken = new HashSet<string>(["contact_details"], StringComparer.Ordinal);

        StableKeySlugifier.MakeUnique("contact_details", taken).Should().Be("contact_details_2");
    }

    [Fact]
    public void SuccessiveCollisions_ShouldCountUp()
    {
        var taken = new HashSet<string>(
            ["contact_details", "contact_details_2", "contact_details_3"],
            StringComparer.Ordinal
        );

        StableKeySlugifier.MakeUnique("contact_details", taken).Should().Be("contact_details_4");
    }

    [Fact]
    public void ASuffixedKey_ShouldStillFitTheColumn()
    {
        // The suffix goes INSIDE the cap, not beyond it -- otherwise a 100-character label produces a
        // 102-character key the column rejects, and the backfill fails halfway through.
        var atCap = new string('a', StableKeySlugifier.MaxLength);
        var taken = new HashSet<string>([atCap], StringComparer.Ordinal);

        var result = StableKeySlugifier.MakeUnique(atCap, taken);

        result.Length.Should().BeLessThanOrEqualTo(StableKeySlugifier.MaxLength);
        result.Should().NotBe(atCap);
        MatchesGrammar(result).Should().BeTrue();
    }

    [Fact]
    public void CollisionCheckingShouldBeCaseSensitive()
    {
        // The column holds lowercase keys only (the slugifier lowercases; the create request's regex
        // forbids uppercase), so a case-insensitive check would guard against something that cannot
        // occur -- and would disagree with the database index, which IS case-sensitive on PostgreSql.
        var taken = new HashSet<string>(["Contact_Details"], StringComparer.Ordinal);

        StableKeySlugifier.MakeUnique("contact_details", taken).Should().Be("contact_details");
    }

    [System.Text.RegularExpressions.GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial System.Text.RegularExpressions.Regex MyRegex();
}
