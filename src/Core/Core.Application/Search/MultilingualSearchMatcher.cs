using System.Text;

namespace Core.Application.Search;

/// <summary>
/// Scores bounded, already-authorized name-search candidates. This is a comparison function, not
/// identity matching: callers must apply tenant and authorization predicates before candidate
/// retrieval and must never use the score to merge records.
/// </summary>
public static class MultilingualSearchMatcher
{
    public const int MinimumAcceptedScore = 7_000;

    /// <summary>
    /// Returns an integer score from 0 through 10,000 when every query token can be matched to a
    /// distinct candidate token within the conservative edit budget. Short tokens require an exact
    /// match; tokens of four or more runes allow one edit.
    /// </summary>
    public static bool TryScore(
        IReadOnlyList<string> queryTokens,
        IReadOnlyList<string> candidateTokens,
        out int score)
    {
        score = 0;
        if (queryTokens.Count == 0 || candidateTokens.Count == 0 || queryTokens.Count > candidateTokens.Count)
        {
            return false;
        }

        var used = new bool[candidateTokens.Count];
        var candidateRuneSets = candidateTokens
            .Select(token => token.EnumerateRunes().Select(rune => rune.Value).ToArray())
            .ToArray();
        var orderedQueryTokens = queryTokens
            .Select(token => (Token: token, Runes: token.EnumerateRunes().Select(rune => rune.Value).ToArray()))
            .OrderByDescending(item => item.Runes.Length)
            .ToArray();
        var scoreTotal = 0;

        foreach (var query in orderedQueryTokens)
        {
            var bestIndex = -1;
            var bestScore = -1;

            for (var index = 0; index < candidateTokens.Count; index++)
            {
                if (used[index])
                {
                    continue;
                }

                var candidateRunes = candidateRuneSets[index];
                var maximumEdits = MaximumEdits(query.Runes.Length);
                var distance = EditDistance(query.Runes, candidateRunes, maximumEdits);
                if (distance > maximumEdits)
                {
                    continue;
                }

                var denominator = Math.Max(query.Runes.Length, candidateRunes.Length);
                var candidateScore = denominator == 0 ? 0 : ((denominator - distance) * 10_000) / denominator;
                if (candidateScore <= bestScore)
                {
                    continue;
                }

                bestIndex = index;
                bestScore = candidateScore;
            }

            if (bestIndex < 0 || bestScore < MinimumAcceptedScore)
            {
                score = 0;
                return false;
            }

            used[bestIndex] = true;
            scoreTotal += bestScore;
        }

        score = scoreTotal / orderedQueryTokens.Length;
        return true;
    }

    private static int MaximumEdits(int tokenLength) => tokenLength >= 4 ? 1 : 0;

    private static int EditDistance(IReadOnlyList<int> left, IReadOnlyList<int> right, int cutoff)
    {
        if (Math.Abs(left.Count - right.Count) > cutoff)
        {
            return cutoff + 1;
        }

        var previous = new int[right.Count + 1];
        var current = new int[right.Count + 1];
        for (var column = 0; column <= right.Count; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= left.Count; row++)
        {
            current[0] = row;
            var rowMinimum = current[0];
            for (var column = 1; column <= right.Count; column++)
            {
                var substitution = left[row - 1] == right[column - 1] ? 0 : 1;
                current[column] = Math.Min(
                    Math.Min(previous[column] + 1, current[column - 1] + 1),
                    previous[column - 1] + substitution);
                rowMinimum = Math.Min(rowMinimum, current[column]);
            }

            if (rowMinimum > cutoff)
            {
                return cutoff + 1;
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Count];
    }
}
