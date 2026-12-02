using Core.Application.Search;

namespace Core.Application.Tests.Search;

public sealed class MultilingualSearchMatcherTests
{
    [Theory]
    [InlineData("cairo", "cairp", 8_000)]
    [InlineData("القاهرة", "القاهزة", 8_571)]
    public void Scores_one_typo_using_unicode_runes(
        string candidate,
        string query,
        int expectedScore
    )
    {
        Assert.True(MultilingualSearchMatcher.TryScore([query], [candidate], out var score));

        Assert.Equal(expectedScore, score);
    }

    [Fact]
    public void Requires_each_query_token_to_match_a_distinct_candidate_token()
    {
        Assert.False(
            MultilingualSearchMatcher.TryScore(["cairo", "cairo"], ["cairo", "branch"], out _)
        );
        Assert.False(MultilingualSearchMatcher.TryScore(["cairo", "branch"], ["cairo"], out _));
    }

    [Fact]
    public void Finds_a_valid_global_assignment_when_the_greedy_choice_would_consume_a_required_token()
    {
        // "abcd" is an exact match for query token "abcd", but "abxd" is the only candidate
        // that can cover "abcd" once "abce" is also assigned. Both valid matches score 7,500.
        Assert.True(
            MultilingualSearchMatcher.TryScore(["abcd", "abce"], ["abcd", "abxd"], out var score)
        );

        Assert.Equal(7_500, score);
    }

    [Fact]
    public void Requires_exact_match_for_short_tokens_and_rejects_distant_candidates()
    {
        Assert.False(MultilingualSearchMatcher.TryScore(["new"], ["few"], out _));
        Assert.False(MultilingualSearchMatcher.TryScore(["cairo"], ["london"], out _));
        Assert.True(MultilingualSearchMatcher.TryScore(["new"], ["new"], out var score));
        Assert.Equal(10_000, score);
    }

    [Fact]
    public void Rejects_token_lists_outside_normalizer_budgets()
    {
        var tooManyTokens = Enumerable
            .Repeat("cairo", MultilingualSearchNormalizer.MaximumTokenCount + 1)
            .ToArray();
        var overlongToken = new string('c', MultilingualSearchNormalizer.MaximumInputLength + 1);
        var overlongValue = new NormalizedSearchText(
            MultilingualSearchNormalizer.CurrentProfileVersion,
            overlongToken,
            ["c"]
        );

        Assert.False(MultilingualSearchMatcher.TryScore(tooManyTokens, tooManyTokens, out _));
        Assert.False(MultilingualSearchMatcher.TryScore([overlongToken], [overlongToken], out _));
        Assert.False(MultilingualSearchMatcher.TryMatch(overlongValue, overlongValue, out _));
    }

    [Theory]
    [InlineData("cairo", "cairo", MultilingualSearchMatchKind.Exact, 10_000)]
    [InlineData("cairo", "cairo sports branch", MultilingualSearchMatchKind.Prefix, 10_000)]
    [InlineData("branch cairo", "cairo sports branch", MultilingualSearchMatchKind.Token, 10_000)]
    [InlineData("cairp", "cairo sports branch", MultilingualSearchMatchKind.Fuzzy, 8_000)]
    public void Classifies_accepted_matches_for_relevance_ordering(
        string queryText,
        string candidateText,
        MultilingualSearchMatchKind expectedKind,
        int expectedScore
    )
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize(queryText, out var query));
        Assert.True(MultilingualSearchNormalizer.TryNormalize(candidateText, out var candidate));

        Assert.True(MultilingualSearchMatcher.TryMatch(query, candidate, out var match));

        Assert.Equal(expectedKind, match.Kind);
        Assert.Equal(expectedScore, match.Score);
    }

    [Fact]
    public void Prefix_classification_does_not_accept_short_or_interior_substrings()
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize("cai", out var shortQuery));
        Assert.True(MultilingualSearchNormalizer.TryNormalize("cairo sports", out var candidate));
        Assert.False(MultilingualSearchMatcher.TryMatch(shortQuery, candidate, out _));

        Assert.True(MultilingualSearchNormalizer.TryNormalize("airo", out var interiorQuery));
        Assert.True(MultilingualSearchNormalizer.TryNormalize("cairo sports", out candidate));
        Assert.True(MultilingualSearchMatcher.TryMatch(interiorQuery, candidate, out var match));
        Assert.Equal(MultilingualSearchMatchKind.Fuzzy, match.Kind);
    }

    [Fact]
    public void Rejects_query_and_candidate_normalized_with_different_profiles()
    {
        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(
                "ى",
                out var legacyQuery,
                MultilingualSearchNormalizer.LegacyProfileVersion
            )
        );
        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(
                "ي",
                out var currentCandidate,
                MultilingualSearchNormalizer.CurrentProfileVersion
            )
        );

        Assert.False(MultilingualSearchMatcher.TryMatch(legacyQuery, currentCandidate, out _));
        var unsupportedProfile = new NormalizedSearchText(
            MultilingualSearchNormalizer.PreviousProfileVersion,
            "cairo",
            ["cairo"]
        );
        Assert.False(
            MultilingualSearchMatcher.TryMatch(unsupportedProfile, unsupportedProfile, out _)
        );
    }

    [Theory]
    [InlineData("القاهره", "القاهرة")]
    [InlineData("مصطفي", "مصطفى")]
    public void Does_not_fuzzy_equate_protected_arabic_letter_pairs(
        string queryText,
        string candidateText
    )
    {
        Assert.False(MultilingualSearchMatcher.TryScore([queryText], [candidateText], out _));
        Assert.True(MultilingualSearchNormalizer.TryNormalize(queryText, out var query));
        Assert.True(MultilingualSearchNormalizer.TryNormalize(candidateText, out var candidate));
        Assert.False(MultilingualSearchMatcher.TryMatch(query, candidate, out _));
    }

    [Fact]
    public void Legacy_normalized_text_is_not_accepted_for_scoring()
    {
        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(
                "مصطفى",
                out var legacy,
                MultilingualSearchNormalizer.LegacyProfileVersion
            )
        );

        Assert.False(MultilingualSearchMatcher.TryMatch(legacy, legacy, out _));
    }
}
