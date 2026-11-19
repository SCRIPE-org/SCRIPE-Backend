using Core.Application.Search;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Provider-agnostic multilingual and typo-tolerant name matcher for bounded PartyKernel candidates.
/// Combines substring matching, <see cref="MultilingualSearchMatcher"/>, and per-token edit distance.
/// </summary>
internal static class PartyFuzzySearchMatcher
{
    public static bool IsMatch(string? candidateEn, string? candidateAr, string queryTerm)
    {
        if (string.IsNullOrWhiteSpace(queryTerm))
        {
            return true;
        }

        var trimmed = queryTerm.Trim();
        return MatchesSingle(candidateEn, trimmed) || MatchesSingle(candidateAr, trimmed);
    }

    public static string[] ExtractSqlProbeSlices(string queryTerm)
    {
        if (string.IsNullOrWhiteSpace(queryTerm))
        {
            return Array.Empty<string>();
        }

        var slices = new List<string>(6);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddSlice(string s)
        {
            if (s.Length >= 2 && seen.Add(s))
            {
                slices.Add(s.ToLowerInvariant());
            }
        }

        var rawTokens = queryTerm
            .Trim()
            .Split(
                [' ', '-', '_', '.', ',', '/', '@'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

        foreach (var tok in rawTokens)
        {
            if (slices.Count >= 6)
            {
                break;
            }

            if (tok.Length <= 3)
            {
                AddSlice(tok);
                continue;
            }

            AddSlice(tok[..2]);
            var mid = tok.Length / 2;
            AddSlice(tok.Substring(mid - 1, 2));
            AddSlice(tok[^2..]);
        }

        if (MultilingualSearchNormalizer.TryNormalize(queryTerm, out var norm))
        {
            foreach (var tok in norm.Tokens)
            {
                if (slices.Count >= 6)
                {
                    break;
                }
                if (tok.Length <= 3)
                {
                    AddSlice(tok);
                }
                else
                {
                    AddSlice(tok[..2]);
                    AddSlice(tok[^2..]);
                }
            }
        }

        return slices.Take(6).ToArray();
    }

    private static bool MatchesSingle(string? candidate, string trimmedQuery)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        if (candidate.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (
            !MultilingualSearchNormalizer.TryNormalize(trimmedQuery, out var normQuery)
            || !MultilingualSearchNormalizer.TryNormalize(candidate, out var normCandidate)
            || normQuery.Tokens.Count == 0
            || normCandidate.Tokens.Count == 0
        )
        {
            return false;
        }

        if (MultilingualSearchMatcher.TryMatch(normQuery, normCandidate, out _))
        {
            return true;
        }

        foreach (var qTok in normQuery.Tokens)
        {
            var maxDist =
                qTok.Length >= 6 ? 2
                : qTok.Length >= 3 ? 1
                : 0;
            var tokenMatched = false;

            foreach (var cTok in normCandidate.Tokens)
            {
                if (cTok.Contains(qTok, StringComparison.Ordinal))
                {
                    tokenMatched = true;
                    break;
                }

                if (maxDist > 0 && Math.Abs(qTok.Length - cTok.Length) <= maxDist)
                {
                    if (ComputeLevenshtein(qTok, cTok) <= maxDist)
                    {
                        tokenMatched = true;
                        break;
                    }
                }
            }

            if (!tokenMatched)
            {
                return false;
            }
        }

        return true;
    }

    private static int ComputeLevenshtein(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.Ordinal))
        {
            return 0;
        }

        var prev = new int[b.Length + 1];
        var curr = new int[b.Length + 1];

        for (var j = 0; j <= b.Length; j++)
        {
            prev[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[b.Length];
    }
}
