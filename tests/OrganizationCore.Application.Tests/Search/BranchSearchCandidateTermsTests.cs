using Core.Application.Search;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Application.Tests.Search;

public sealed class BranchSearchCandidateTermsTests
{
    [Theory]
    [InlineData("abcd", "abxd")]
    [InlineData("abcde", "abxde")]
    public void Candidate_index_retains_terms_shared_by_an_accepted_short_typo(
        string query,
        string candidate
    )
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize(query, out var normalizedQuery));
        Assert.True(
            MultilingualSearchNormalizer.TryNormalize(candidate, out var normalizedCandidate)
        );
        Assert.True(
            MultilingualSearchMatcher.TryScore(
                normalizedQuery.Tokens,
                normalizedCandidate.Tokens,
                out _
            )
        );

        var persistedTerms = BranchSearchCandidateTerms.BuildIndexTerms(normalizedCandidate.Tokens);
        var queryTerms = BranchSearchCandidateTerms.BuildQueryTerms(normalizedQuery.Tokens);

        Assert.Contains(
            persistedTerms.Intersect(queryTerms, StringComparer.Ordinal),
            term => term.Length == 2
        );
        Assert.Contains(BranchSearchCandidateTerms.CurrentIndexMarker, persistedTerms);
    }

    [Fact]
    public void Long_tokens_keep_trigram_index_size_without_candidate_bigrams()
    {
        Assert.True(MultilingualSearchNormalizer.TryNormalize("organization", out var normalized));

        var terms = BranchSearchCandidateTerms.BuildIndexTerms(normalized.Tokens);

        Assert.Contains("org", terms);
        Assert.DoesNotContain("or", terms);
        Assert.Contains(BranchSearchCandidateTerms.CurrentIndexMarker, terms);
    }

    [Fact]
    public void Empty_normalized_name_still_gets_an_index_completion_marker()
    {
        var terms = BranchSearchCandidateTerms.BuildIndexTerms(Array.Empty<string>());

        Assert.Equal([BranchSearchCandidateTerms.CurrentIndexMarker], terms);
    }

    [Fact]
    public void Profile_upgrade_dual_writes_current_and_previous_search_terms_for_rollback()
    {
        var profileTerms = BranchSearchCandidateTerms.BuildVersionedIndexTerms("कि");

        Assert.Contains(
            profileTerms,
            profile =>
                profile.ProfileVersion == MultilingualSearchNormalizer.CurrentProfileVersion
                && profile.Terms.Contains("कि", StringComparer.Ordinal)
        );
        Assert.Contains(
            profileTerms,
            profile =>
                profile.ProfileVersion == MultilingualSearchNormalizer.PreviousProfileVersion
                && profile.Terms.Contains("क", StringComparer.Ordinal)
        );
    }
}
