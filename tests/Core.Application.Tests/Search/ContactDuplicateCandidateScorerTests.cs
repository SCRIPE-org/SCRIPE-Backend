using Core.Application.Search;

namespace Core.Application.Tests.Search;

public sealed class ContactDuplicateCandidateScorerTests
{
    [Fact]
    public void Scores_only_prepared_fields_and_returns_permission_safe_deterministic_order()
    {
        var queryName = Name("Mariam Hassan");
        var queryEmail = Email("Mariam@BÜCHER.DE");
        var queryPhone = Phone("+1 (202) 555-0100", "US");
        ContactDuplicateCandidateInput[] candidates =
        [
            new(Name("Mariam Hasaan"), null, null),
            new(Name("Hassan Mariam"), null, null),
            new(Name("Mariam Hassan Ahmed"), null, null),
            new(Name("Mariam Hassan"), null, null),
            new(null, Email("Mariam@xn--bcher-kva.de"), null),
            new(null, null, Phone("+12025550100", "US")),
        ];

        Assert.True(ContactDuplicateCandidateScorer.TryScore(
            queryName,
            queryEmail,
            queryPhone,
            candidates,
            out var matches));

        Assert.Collection(
            matches,
            match => Assert.Equal(new ContactDuplicateCandidateMatch(4, ContactDuplicateMatchKind.ExactContact, 10_000), match),
            match => Assert.Equal(new ContactDuplicateCandidateMatch(5, ContactDuplicateMatchKind.ExactContact, 10_000), match),
            match => Assert.Equal(new ContactDuplicateCandidateMatch(3, ContactDuplicateMatchKind.ExactName, 10_000), match),
            match => Assert.Equal(new ContactDuplicateCandidateMatch(2, ContactDuplicateMatchKind.NamePrefix, 10_000), match),
            match => Assert.Equal(new ContactDuplicateCandidateMatch(1, ContactDuplicateMatchKind.NameToken, 10_000), match),
            match => Assert.Equal(new ContactDuplicateCandidateMatch(0, ContactDuplicateMatchKind.NameFuzzy, 9_166), match));
    }

    [Fact]
    public void Email_match_uses_the_conservative_versioned_key_not_alias_or_local_case_rules()
    {
        var query = Email("First.Last+tag@BÜCHER.DE");
        ContactDuplicateCandidateInput[] candidates =
        [
            new(null, Email("First.Last+tag@xn--bcher-kva.de"), null),
            new(null, Email("first.last+tag@bücher.de"), null),
            new(null, Email("FirstLast@bücher.de"), null),
        ];

        Assert.True(ContactDuplicateCandidateScorer.TryScore(null, query, null, candidates, out var matches));

        Assert.Equal([0], matches.Select(match => match.CandidateIndex));
        Assert.Equal(ContactDuplicateMatchKind.ExactContact, matches[0].Kind);
    }

    [Fact]
    public void Phone_matches_only_the_same_explicit_region_scoped_key()
    {
        var query = Phone("+1-202-555-0100", "US");
        ContactDuplicateCandidateInput[] candidates =
        [
            new(null, null, Phone("+1 (202) 555 0100", "US")),
            new(null, null, Phone("+1-202-555-0100", "CA")),
            new(null, null, ContactSearchNormalizer.NormalizePhone("2025550100", null)),
        ];

        Assert.True(ContactDuplicateCandidateScorer.TryScore(null, null, query, candidates, out var matches));

        Assert.Equal([0], matches.Select(match => match.CandidateIndex));
        Assert.All(matches, match => Assert.Equal(ContactDuplicateMatchKind.ExactContact, match.Kind));
    }

    [Fact]
    public void Rejects_invalid_query_profiles_and_unbounded_candidate_sets_fail_closed()
    {
        var currentName = Name("Mariam Hassan");
        var staleName = new NormalizedSearchText(
            MultilingualSearchNormalizer.LegacyProfileVersion,
            currentName.Value,
            currentName.Tokens);

        Assert.False(ContactDuplicateCandidateScorer.TryScore(
            staleName,
            null,
            null,
            [],
            out var staleMatches));
        Assert.Empty(staleMatches);

        var tooManyCandidates = Enumerable.Repeat(
            new ContactDuplicateCandidateInput(currentName, null, null),
            ContactDuplicateCandidateScorer.MaximumCandidateCount + 1).ToArray();
        Assert.False(ContactDuplicateCandidateScorer.TryScore(
            currentName,
            null,
            null,
            tooManyCandidates,
            out var boundedMatches));
        Assert.Empty(boundedMatches);
    }

    [Fact]
    public void Short_name_typo_is_not_accepted_and_result_limit_is_bounded()
    {
        var queryName = Name("Ali");
        ContactDuplicateCandidateInput[] candidates =
        [
            new(Name("Ala"), null, null),
            new(Name("Ali Omar"), null, null),
        ];

        Assert.True(ContactDuplicateCandidateScorer.TryScore(
            queryName,
            null,
            null,
            candidates,
            out var matches,
            maximumResults: 1));

        Assert.Collection(matches,
            match => Assert.Equal(new ContactDuplicateCandidateMatch(1, ContactDuplicateMatchKind.NameToken, 10_000), match));
    }

    private static NormalizedSearchText Name(string value)
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize(value, out var normalized));
        return normalized;
    }

    private static NormalizedSearchEmail Email(string value)
    {
        Assert.True(ContactSearchNormalizer.TryNormalizeEmail(value, out var normalized));
        return normalized;
    }

    private static NormalizedSearchPhone Phone(string value, string region) =>
        ContactSearchNormalizer.NormalizePhone(value, region);
}
