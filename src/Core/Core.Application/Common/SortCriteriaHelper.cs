namespace Core.Application.Common;

/// <summary>
/// Shared helpers for allowlist-based query sorting and field-level-security (FLS) sort suppression.
/// </summary>
public static class SortCriteriaHelper
{
    /// <summary>
    /// Normalizes a <c>sortBy</c> token to a trimmed lowercase key, or <see langword="null"/> when empty.
    /// </summary>
    public static string? NormalizeKey(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) ? null : sortBy.Trim().ToLowerInvariant();

    /// <summary>
    /// Parses <c>sortDirection</c>; defaults to descending unless explicitly <c>"asc"</c>.
    /// </summary>
    public static bool IsDescending(string? sortDirection) =>
        !string.Equals(sortDirection?.Trim(), "asc", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Suppresses <paramref name="sortBy"/> (returning <see langword="null"/>) when the target column is
    /// restricted by FLS or listed in <paramref name="additionalBlockedKeys"/>, preventing FLS sort-oracle leakage.
    /// </summary>
    public static string? SuppressRestrictedSortBy(
        string? sortBy,
        IReadOnlySet<string>? restrictedFields,
        params string[] additionalBlockedKeys
    )
    {
        var normalized = NormalizeKey(sortBy);
        if (normalized is null)
        {
            return null;
        }

        if (restrictedFields is not null)
        {
            foreach (var restrictedField in restrictedFields)
            {
                if (string.Equals(restrictedField, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
            }
        }

        foreach (var blockedKey in additionalBlockedKeys)
        {
            if (string.Equals(blockedKey, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return normalized;
    }
}
