namespace CRM.Infrastructure.Persistence.Repositories;

/// <summary>
/// Shared normalization helper for typed allowlist server-side sorting across CRM repositories.
/// </summary>
internal static class CrmSortDirectionHelper
{
    /// <summary>
    /// Normalizes a raw <c>sortBy</c> query key to trimmed lowercase for typed switch matching.
    /// </summary>
    public static string? NormalizeKey(string? sortBy) =>
        string.IsNullOrWhiteSpace(sortBy) ? null : sortBy.Trim().ToLowerInvariant();

    /// <summary>
    /// Determines whether sorting should be descending (default unless explicitly <c>"asc"</c>, case-insensitive).
    /// </summary>
    public static bool IsDescending(string? sortDirection) =>
        !string.Equals(sortDirection?.Trim(), "asc", StringComparison.OrdinalIgnoreCase);
}
