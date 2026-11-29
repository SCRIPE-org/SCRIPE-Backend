using System.Text;
using Core.Application.Search;

namespace OrganizationCore.Infrastructure.Persistence;

/// <summary>
/// Keeps the module-owned persisted candidate terms and query terms aligned. Trigrams are the
/// default; short four- and five-rune tokens also use bigrams so an accepted single edit cannot
/// disappear before the shared fuzzy scorer evaluates it. The marker is emitted even when a
/// normalized name has no tokens, distinguishing an indexed empty key from a row awaiting backfill.
/// </summary>
internal static class BranchSearchCandidateTerms
{
    public const string CurrentIndexMarker = "~cand-v2";
    public const int CurrentIndexVersion = 2;
    public const int MaximumQueryTerms = 256;

    public static IReadOnlyCollection<string> BuildIndexTerms(IReadOnlyList<string> tokens)
    {
        var terms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            var runes = token.EnumerateRunes().ToArray();
            if (runes.Length < 3)
            {
                terms.Add(token);
                continue;
            }

            AddNgrams(terms, runes, 3);
            if (runes.Length <= 5)
            {
                AddNgrams(terms, runes, 2);
            }
        }

        terms.Add(CurrentIndexMarker);

        return terms;
    }

    public static string[] BuildQueryTerms(IReadOnlyList<string> tokens)
    {
        var terms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            var runes = token.EnumerateRunes().ToArray();
            if (runes.Length < 4)
            {
                terms.Add(token);
                continue;
            }

            AddNgrams(terms, runes, 3);
            if (terms.Count >= MaximumQueryTerms)
            {
                return terms.Take(MaximumQueryTerms).ToArray();
            }

            if (runes.Length <= 5)
            {
                AddNgrams(terms, runes, 2);
            }

            if (terms.Count >= MaximumQueryTerms)
            {
                return terms.Take(MaximumQueryTerms).ToArray();
            }
        }

        return terms.ToArray();
    }

    /// <summary>
    /// Writes current and immediately previous profile terms. The previous profile is retained
    /// during the manual backfill window and supports rollback to the prior application version.
    /// </summary>
    public static IReadOnlyList<(int ProfileVersion, string[] Terms)> BuildVersionedIndexTerms(
        string? input
    )
    {
        var profiles = new List<(int ProfileVersion, string[] Terms)>(capacity: 2);
        if (MultilingualSearchNormalizer.TryNormalize(input, out var current))
        {
            profiles.Add((current.ProfileVersion, BuildIndexTerms(current.Tokens).ToArray()));
        }
        else
        {
            profiles.Add(
                (MultilingualSearchNormalizer.CurrentProfileVersion, BuildIndexTerms([]).ToArray())
            );
        }

        if (
            MultilingualSearchNormalizer.TryNormalize(
                input,
                out var previous,
                MultilingualSearchNormalizer.PreviousProfileVersion
            )
        )
        {
            profiles.Add((previous.ProfileVersion, BuildIndexTerms(previous.Tokens).ToArray()));
        }

        return profiles;
    }

    private static void AddNgrams(HashSet<string> terms, IReadOnlyList<Rune> runes, int length)
    {
        for (var index = 0; index <= runes.Count - length; index++)
        {
            terms.Add(
                string.Concat(runes.Skip(index).Take(length).Select(rune => rune.ToString()))
            );
        }
    }
}
