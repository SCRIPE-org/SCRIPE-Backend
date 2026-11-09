using Core.Application.Search;

namespace Core.Application.Tests.Search;

/// <summary>
/// Small, synthetic acceptance corpus for the shared name matcher. These examples
/// record intended rank classes and explicit collision boundaries; they are not a
/// benchmark and do not claim production precision or recall.
/// </summary>
public sealed class MultilingualSearchRelevanceCorpusTests
{
    private static readonly SearchCase[] Cases =
    [
        new("English exact", "cairo", "cairo", MultilingualSearchMatchKind.Exact),
        new(
            "English token-boundary prefix",
            "cairo",
            "cairo sports branch",
            MultilingualSearchMatchKind.Prefix
        ),
        new(
            "English reordered tokens",
            "sports cairo",
            "cairo sports branch",
            MultilingualSearchMatchKind.Token
        ),
        new(
            "English one-edit typo",
            "cairp",
            "cairo sports branch",
            MultilingualSearchMatchKind.Fuzzy
        ),
        new("Arabic diacritics", "اَلْقَاهِرَة", "القاهرة", MultilingualSearchMatchKind.Exact),
        new("Arabic one-edit typo", "القاهزة", "القاهرة", MultilingualSearchMatchKind.Fuzzy),
        new("Reject short English near-match", "new", "few", null),
        new("Reject distant English name", "cairo", "london", null),
        new("Reject protected Arabic taa-marbuta/heh pair", "القاهره", "القاهرة", null),
        new("Reject protected Arabic alif-maqsura/yaa pair", "مصطفي", "مصطفى", null),
    ];

    [Fact]
    public void Synthetic_bilingual_corpus_preserves_expected_match_classes_and_rejections()
    {
        foreach (var testCase in Cases)
        {
            Assert.True(
                MultilingualSearchNormalizer.TryNormalize(testCase.Query, out var query),
                $"Query normalization failed for '{testCase.Label}'."
            );
            Assert.True(
                MultilingualSearchNormalizer.TryNormalize(testCase.Candidate, out var candidate),
                $"Candidate normalization failed for '{testCase.Label}'."
            );

            var accepted = MultilingualSearchMatcher.TryMatch(query, candidate, out var match);

            Assert.Equal(testCase.ExpectedMatchKind is not null, accepted);
            if (testCase.ExpectedMatchKind is { } expectedMatchKind)
            {
                Assert.Equal(expectedMatchKind, match.Kind);
                Assert.InRange(match.Score, MultilingualSearchMatcher.MinimumAcceptedScore, 10_000);
            }
        }
    }

    [Fact]
    public void Match_class_order_is_most_relevant_first_for_deterministic_ranking()
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize("cairo", out var query));
        var candidates = new[]
        {
            "cairo sports branch",
            "cairp sports branch",
            "sports cairo branch",
            "cairo",
        };

        var rankedKinds = candidates
            .Select(candidateText =>
            {
                Assert.True(
                    MultilingualSearchNormalizer.TryNormalize(candidateText, out var candidate)
                );
                Assert.True(MultilingualSearchMatcher.TryMatch(query, candidate, out var match));
                return match.Kind;
            })
            .Order()
            .ToArray();

        Assert.Equal(
            [
                MultilingualSearchMatchKind.Exact,
                MultilingualSearchMatchKind.Prefix,
                MultilingualSearchMatchKind.Token,
                MultilingualSearchMatchKind.Fuzzy,
            ],
            rankedKinds
        );
    }

    private sealed record SearchCase(
        string Label,
        string Query,
        string Candidate,
        MultilingualSearchMatchKind? ExpectedMatchKind
    );
}
