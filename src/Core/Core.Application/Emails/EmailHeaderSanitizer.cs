using System.Text.RegularExpressions;

namespace Core.Application.Emails;

/// <summary>
/// Sanitizes email header, subject, display-name, and recipient-address values to prevent
/// CR/LF header injection and control-character smuggling across email composers and transports.
/// </summary>
public static partial class EmailHeaderSanitizer
{
    /// <summary>
    /// Strips CR, LF, NUL, ASCII control characters, and Unicode line/paragraph separators
    /// from an email header or subject segment, collapsing resulting whitespace runs to a single space.
    /// </summary>
    /// <param name="value">The raw untrusted header, display-name, or subject text.</param>
    /// <returns>A single-line sanitized header string, or <see cref="string.Empty"/> when blank.</returns>
    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var replaced = HeaderControlAndLineBreakRegex().Replace(value, " ");
        var collapsed = MultiWhitespaceRegex().Replace(replaced, " ");
        return collapsed.Trim();
    }

    /// <summary>
    /// Removes CR, LF, control characters, Unicode line/paragraph separators, and whitespace
    /// from a single email address header value.
    /// </summary>
    /// <param name="address">The raw email address string.</param>
    /// <returns>The trimmed email address free of line breaks and control characters, or <see cref="string.Empty"/> when blank.</returns>
    public static string SanitizeAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return string.Empty;
        }

        var cleaned = HeaderControlAndLineBreakRegex().Replace(address, string.Empty);
        cleaned = MultiWhitespaceRegex().Replace(cleaned, string.Empty);
        return cleaned.Trim();
    }

    [GeneratedRegex(@"[\x00-\x1F\x7F\u0085\u2028\u2029]+")]
    private static partial Regex HeaderControlAndLineBreakRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiWhitespaceRegex();
}
