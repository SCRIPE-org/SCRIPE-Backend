using Core.Application.Search;

namespace Core.Application.Tests.Search;

public sealed class MultilingualSearchMatcherTests
{
    [Theory]
    [InlineData("cairo", "cairp", 8_000)]
    [InlineData("القاهرة", "القاهره", 8_571)]
    public void Scores_one_typo_using_unicode_runes(string candidate, string query, int expectedScore)
    {
        Assert.True(MultilingualSearchMatcher.TryScore([query], [candidate], out var score));

        Assert.Equal(expectedScore, score);
    }

    [Fact]
    public void Requires_each_query_token_to_match_a_distinct_candidate_token()
    {
        Assert.False(MultilingualSearchMatcher.TryScore(
            ["cairo", "cairo"], ["cairo", "branch"], out _));
        Assert.False(MultilingualSearchMatcher.TryScore(
            ["cairo", "branch"], ["cairo"], out _));
    }

    [Fact]
    public void Requires_exact_match_for_short_tokens_and_rejects_distant_candidates()
    {
        Assert.False(MultilingualSearchMatcher.TryScore(["new"], ["few"], out _));
        Assert.False(MultilingualSearchMatcher.TryScore(["cairo"], ["london"], out _));
        Assert.True(MultilingualSearchMatcher.TryScore(["new"], ["new"], out var score));
        Assert.Equal(10_000, score);
    }
}
