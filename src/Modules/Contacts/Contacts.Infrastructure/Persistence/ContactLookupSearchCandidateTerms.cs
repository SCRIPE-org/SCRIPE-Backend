using System.Text;
using Core.Application.Search;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Module-owned index and query grams for normalized Contact names. Current and immediately previous
/// profiles are retained so a profile rollback can continue reading keys written by the new build.
/// </summary>
internal static class ContactLookupSearchCandidateTerms
{
    public const int IndexVersion = 1;
    public const int MaximumQueryTerms = 256;
    public const string IndexedMarkerField = "__indexed";
    public const string IndexedMarkerTerm = "complete";

    public static IReadOnlyList<string> BuildIndexTerms(IReadOnlyList<string> tokens)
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
                AddNgrams(terms, runes, 2);
        }

        return terms.ToArray();
    }

    public static IReadOnlyList<string> BuildQueryTerms(IReadOnlyList<string> tokens)
    {
        var terms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in tokens)
        {
            var runes = token.EnumerateRunes().ToArray();
            if (runes.Length < 4)
            {
                terms.Add(token);
            }
            else
            {
                AddNgrams(terms, runes, 3);
                if (runes.Length <= 5)
                    AddNgrams(terms, runes, 2);
            }

            if (terms.Count >= MaximumQueryTerms)
                return terms.Take(MaximumQueryTerms).ToArray();
        }

        return terms.ToArray();
    }

    public static IReadOnlyList<(
        int Version,
        IReadOnlyList<string> Terms
    )> BuildVersionedIndexTerms(string? value)
    {
        var result = new List<(int, IReadOnlyList<string>)>(2);
        if (MultilingualSearchNormalizer.TryNormalize(value, out var current))
            result.Add((current.ProfileVersion, BuildIndexTerms(current.Tokens)));

        if (
            MultilingualSearchNormalizer.TryNormalize(
                value,
                out var previous,
                MultilingualSearchNormalizer.PreviousProfileVersion
            )
        )
            result.Add((previous.ProfileVersion, BuildIndexTerms(previous.Tokens)));

        return result;
    }

    public static IReadOnlyList<(
        int Version,
        IReadOnlyList<string[]> TokenTerms
    )> BuildVersionedQueryTokenTerms(string value)
    {
        var result = new List<(int, IReadOnlyList<string[]>)>(3);
        foreach (
            var version in new[]
            {
                MultilingualSearchNormalizer.CurrentProfileVersion,
                MultilingualSearchNormalizer.PreviousProfileVersion,
                MultilingualSearchNormalizer.LegacyProfileVersion,
            }
        )
        {
            if (MultilingualSearchNormalizer.TryNormalize(value, out var normalized, version))
            {
                var tokenTerms = normalized
                    .Tokens.Select(token => BuildQueryTerms([token]).ToArray())
                    .ToArray();
                result.Add((version, tokenTerms));
            }
        }

        return result;
    }

    private static void AddNgrams(HashSet<string> terms, IReadOnlyList<Rune> runes, int length)
    {
        for (var index = 0; index <= runes.Count - length; index++)
            terms.Add(
                string.Concat(runes.Skip(index).Take(length).Select(rune => rune.ToString()))
            );
    }
}
