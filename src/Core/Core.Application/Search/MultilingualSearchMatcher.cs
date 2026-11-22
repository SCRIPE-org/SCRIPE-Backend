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
    private const int MinimumPrefixRunes = 4;

    /// <summary>
    /// Scores a current-profile normalized query against an already-authorized current-profile
    /// candidate and classifies the accepted match for deterministic result ordering. Legacy
    /// normalized text is retrieval-only and cannot be scored. Classification never broadens the
    /// underlying token/edit-distance acceptance rules.
    /// </summary>
    /// <param name="query">The bounded normalized request text.</param>
    /// <param name="candidate">The bounded normalized candidate text.</param>
    /// <param name="match">The category and score when every query token matches.</param>
    /// <returns><see langword="true"/> only when the existing conservative matcher accepts the candidate.</returns>
    public static bool TryMatch(
        NormalizedSearchText query,
        NormalizedSearchText candidate,
        out MultilingualSearchMatch match
    )
    {
        match = default;
        if (
            query.Value is null
            || candidate.Value is null
            || query.Value.Length > MultilingualSearchNormalizer.MaximumInputLength
            || candidate.Value.Length > MultilingualSearchNormalizer.MaximumInputLength
            || query.ProfileVersion != MultilingualSearchNormalizer.CurrentProfileVersion
            || candidate.ProfileVersion != MultilingualSearchNormalizer.CurrentProfileVersion
        )
        {
            return false;
        }

        if (!TryScore(query.Tokens, candidate.Tokens, out var score))
        {
            return false;
        }

        var kind =
            string.Equals(query.Value, candidate.Value, StringComparison.Ordinal)
                ? MultilingualSearchMatchKind.Exact
            : IsSafePrefix(query.Value, candidate.Value) ? MultilingualSearchMatchKind.Prefix
            : score == 10_000 ? MultilingualSearchMatchKind.Token
            : MultilingualSearchMatchKind.Fuzzy;

        match = new MultilingualSearchMatch(kind, score);
        return true;
    }

    /// <summary>
    /// Returns an integer score from 0 through 10,000 when every current-profile query token can be
    /// matched to a distinct candidate token within the conservative edit budget. Short tokens
    /// require an exact match; tokens of four or more runes allow one edit. The protected Arabic
    /// pairs ة/ه and ى/ي are not treated as typos. Both lists must fit the normalizer's maximum
    /// token-count and input-length budgets; otherwise the method fails closed.
    /// </summary>
    public static bool TryScore(
        IReadOnlyList<string> queryTokens,
        IReadOnlyList<string> candidateTokens,
        out int score
    )
    {
        score = 0;
        if (
            queryTokens.Count == 0
            || candidateTokens.Count == 0
            || queryTokens.Count > MultilingualSearchNormalizer.MaximumTokenCount
            || candidateTokens.Count > MultilingualSearchNormalizer.MaximumTokenCount
            || queryTokens.Count > candidateTokens.Count
            || !FitsNormalizedInputBudget(queryTokens)
            || !FitsNormalizedInputBudget(candidateTokens)
        )
        {
            return false;
        }

        var candidateRuneSets = candidateTokens
            .Select(token => token.EnumerateRunes().Select(rune => rune.Value).ToArray())
            .ToArray();
        var queryRuneSets = queryTokens
            .Select(token =>
                (Token: token, Runes: token.EnumerateRunes().Select(rune => rune.Value).ToArray())
            )
            .ToArray();
        var pairScores = new int[queryRuneSets.Length, candidateRuneSets.Length];

        for (var queryIndex = 0; queryIndex < queryRuneSets.Length; queryIndex++)
        {
            var query = queryRuneSets[queryIndex];
            var maximumEdits = MaximumEdits(query.Runes.Length);

            for (
                var candidateIndex = 0;
                candidateIndex < candidateRuneSets.Length;
                candidateIndex++
            )
            {
                var candidateRunes = candidateRuneSets[candidateIndex];
                if (IsProtectedArabicVariantOnly(query.Runes, candidateRunes))
                {
                    continue;
                }

                var distance = EditDistance(query.Runes, candidateRunes, maximumEdits);
                if (distance > maximumEdits)
                {
                    continue;
                }

                var denominator = Math.Max(query.Runes.Length, candidateRunes.Length);
                var candidateScore =
                    denominator == 0 ? 0 : ((denominator - distance) * 10_000) / denominator;
                if (candidateScore >= MinimumAcceptedScore)
                    pairScores[queryIndex, candidateIndex] = candidateScore;
            }
        }

        if (!TryFindMaximumWeightAssignment(pairScores, out var scoreTotal))
            return false;

        score = scoreTotal / queryRuneSets.Length;
        return true;
    }

    /// <summary>
    /// Finds the best one-to-one token assignment with the Hungarian algorithm. Greedily taking each
    /// query token's best candidate can reject a valid search when that candidate is the only match for
    /// another token. Token budgets are capped by the normalizer, keeping this O(n^2 * m) assignment
    /// bounded for every search candidate.
    /// </summary>
    private static bool TryFindMaximumWeightAssignment(int[,] scores, out int totalScore)
    {
        totalScore = 0;
        var rowCount = scores.GetLength(0);
        var columnCount = scores.GetLength(1);
        if (rowCount == 0 || rowCount > columnCount)
            return false;

        const int forbiddenCost = 1_000_000;
        const int infinity = int.MaxValue / 4;
        var rowPotentials = new int[rowCount + 1];
        var columnPotentials = new int[columnCount + 1];
        var assignedRowByColumn = new int[columnCount + 1];
        var previousColumn = new int[columnCount + 1];

        for (var row = 1; row <= rowCount; row++)
        {
            assignedRowByColumn[0] = row;
            var currentColumn = 0;
            var minimumReducedCost = Enumerable.Repeat(infinity, columnCount + 1).ToArray();
            var usedColumns = new bool[columnCount + 1];

            do
            {
                usedColumns[currentColumn] = true;
                var currentRow = assignedRowByColumn[currentColumn];
                var delta = infinity;
                var nextColumn = 0;

                for (var column = 1; column <= columnCount; column++)
                {
                    if (usedColumns[column])
                        continue;

                    var pairScore = scores[currentRow - 1, column - 1];
                    var cost = pairScore == 0 ? forbiddenCost : -pairScore;
                    var reducedCost = cost - rowPotentials[currentRow] - columnPotentials[column];
                    if (reducedCost < minimumReducedCost[column])
                    {
                        minimumReducedCost[column] = reducedCost;
                        previousColumn[column] = currentColumn;
                    }

                    if (minimumReducedCost[column] < delta)
                    {
                        delta = minimumReducedCost[column];
                        nextColumn = column;
                    }
                }

                for (var column = 0; column <= columnCount; column++)
                {
                    if (usedColumns[column])
                    {
                        rowPotentials[assignedRowByColumn[column]] += delta;
                        columnPotentials[column] -= delta;
                    }
                    else
                    {
                        minimumReducedCost[column] -= delta;
                    }
                }

                currentColumn = nextColumn;
            } while (assignedRowByColumn[currentColumn] != 0);

            do
            {
                var priorColumn = previousColumn[currentColumn];
                assignedRowByColumn[currentColumn] = assignedRowByColumn[priorColumn];
                currentColumn = priorColumn;
            } while (currentColumn != 0);
        }

        for (var column = 1; column <= columnCount; column++)
        {
            var row = assignedRowByColumn[column];
            if (row == 0)
                continue;

            var pairScore = scores[row - 1, column - 1];
            if (pairScore < MinimumAcceptedScore)
                return false;

            totalScore += pairScore;
        }

        return true;
    }

    private static int MaximumEdits(int tokenLength) => tokenLength >= 4 ? 1 : 0;

    private static bool FitsNormalizedInputBudget(IReadOnlyList<string> tokens)
    {
        var length = tokens.Count - 1;
        if (length > MultilingualSearchNormalizer.MaximumInputLength)
        {
            return false;
        }

        foreach (var token in tokens)
        {
            if (
                string.IsNullOrEmpty(token)
                || token.Length > MultilingualSearchNormalizer.MaximumInputLength - length
            )
            {
                return false;
            }

            length += token.Length;
        }

        return true;
    }

    private static bool IsProtectedArabicVariantOnly(
        IReadOnlyList<int> left,
        IReadOnlyList<int> right
    )
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        var hasProtectedVariant = false;
        for (var index = 0; index < left.Count; index++)
        {
            if (left[index] == right[index])
            {
                continue;
            }

            if (!IsProtectedArabicVariantPair(left[index], right[index]))
            {
                return false;
            }

            hasProtectedVariant = true;
        }

        return hasProtectedVariant;
    }

    private static bool IsProtectedArabicVariantPair(int left, int right) =>
        left == 0x0629 && right == 0x0647
        || left == 0x0647 && right == 0x0629
        || left == 0x0649 && right == 0x064A
        || left == 0x064A && right == 0x0649;

    private static bool IsSafePrefix(string query, string candidate)
    {
        var queryRuneCount = query.EnumerateRunes().Count();
        if (
            queryRuneCount < MinimumPrefixRunes
            || candidate.Length <= query.Length
            || !candidate.StartsWith(query, StringComparison.Ordinal)
        )
        {
            return false;
        }

        // A prefix must end at a token boundary. The normalizer has already removed punctuation
        // and joined tokens with one ASCII space, so this does not treat an interior substring as a prefix.
        return candidate[query.Length] == ' ';
    }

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
                    previous[column - 1] + substitution
                );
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

/// <summary>Ordered match classes for search ranking; lower enum values have higher relevance.</summary>
public enum MultilingualSearchMatchKind
{
    /// <summary>The normalized query and candidate are identical.</summary>
    Exact = 0,

    /// <summary>The full query is a token-boundary prefix of the candidate.</summary>
    Prefix = 1,

    /// <summary>Every query token matches a distinct candidate token exactly, with other tokens allowed.</summary>
    Token = 2,

    /// <summary>Every query token matches under the conservative bounded one-edit rule.</summary>
    Fuzzy = 3,
}

/// <summary>A permission-safe rank signal for an accepted text candidate.</summary>
/// <param name="Kind">The explainable match class used for ordering.</param>
/// <param name="Score">The existing 0–10,000 token similarity score.</param>
public readonly record struct MultilingualSearchMatch(MultilingualSearchMatchKind Kind, int Score);
