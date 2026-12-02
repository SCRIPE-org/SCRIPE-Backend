namespace Identity.Application.Abstractions;

/// <summary>
/// Sanitizes relative post-login/post-link return paths persisted in federation tickets
/// so open redirects, protocol-relative URLs (<c>//</c>), backslashes, and control
/// characters are rejected before issuance and before handoff (<c>GAP-04</c>).
/// </summary>
public static class ReturnPathSanitizer
{
    /// <summary>
    /// Returns <paramref name="returnPath"/> when it is a safe relative application path
    /// starting with a single <c>/</c>; otherwise returns <paramref name="defaultPath"/>.
    /// </summary>
    public static string Sanitize(string? returnPath, string defaultPath = "/")
    {
        if (string.IsNullOrWhiteSpace(returnPath))
            return defaultPath;

        var trimmed = returnPath.Trim();
        if (
            !trimmed.StartsWith('/')
            || trimmed.StartsWith("//", StringComparison.Ordinal)
            || trimmed.StartsWith("/\\", StringComparison.Ordinal)
            || trimmed.Contains('\\')
            // On Unix/Linux, .NET parses leading-'/' paths as implicit file:// URIs;
            // explicit file:// inputs already fail the leading-'/' guard above.
            || (
                Uri.TryCreate(trimmed, UriKind.Absolute, out var absoluteUri) && !absoluteUri.IsFile
            )
        )
        {
            return defaultPath;
        }

        foreach (var ch in trimmed)
        {
            if (char.IsControl(ch))
                return defaultPath;
        }

        return trimmed;
    }
}
