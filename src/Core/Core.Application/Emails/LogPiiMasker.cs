namespace Core.Application.Emails;

/// <summary>
/// Redacts email addresses and telephone numbers for structured diagnostic logs while stripping
/// CR/LF and control-character log-injection payloads via <see cref="EmailHeaderSanitizer"/>.
/// </summary>
public static class LogPiiMasker
{
    /// <summary>
    /// Masks an email address to preserve only the first local-part character and domain
    /// (for example, <c>a***@example.com</c>) while stripping control characters.
    /// </summary>
    /// <param name="email">The raw recipient or sender email address.</param>
    /// <returns>A masked single-line email identifier, or <c>[redacted]</c> when blank or malformed.</returns>
    public static string MaskEmail(string? email)
    {
        var cleaned = EmailHeaderSanitizer.SanitizeAddress(email);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return "[redacted]";
        }

        var atIndex = cleaned.IndexOf('@', StringComparison.Ordinal);
        if (atIndex <= 0 || atIndex >= cleaned.Length - 1)
        {
            return "[redacted-email]";
        }

        var localFirst = cleaned[0];
        var domain = cleaned[(atIndex + 1)..];
        return $"{localFirst}***@{domain}";
    }

    /// <summary>
    /// Masks a telephone number to preserve only the leading dial prefix and trailing two digits
    /// (for example, <c>+20***78</c>) while stripping CR/LF and trailing non-phone tokens.
    /// </summary>
    /// <param name="phoneNumber">The raw telephone number.</param>
    /// <returns>A masked single-line phone identifier, or <c>[redacted]</c> when blank.</returns>
    public static string MaskPhone(string? phoneNumber)
    {
        var sanitized = EmailHeaderSanitizer.Sanitize(phoneNumber);
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            return "[redacted]";
        }

        // Take only the leading dial token so injected trailing text after CR/LF->space is dropped.
        var spaceIdx = sanitized.IndexOf(' ', StringComparison.Ordinal);
        var dialToken = spaceIdx > 0 ? sanitized[..spaceIdx] : sanitized;

        if (dialToken.Length <= 4)
        {
            return "***";
        }

        var prefixLen = dialToken.StartsWith('+') ? Math.Min(3, dialToken.Length - 2) : 2;
        var prefix = dialToken[..prefixLen];
        var suffix = dialToken[^2..];
        return $"{prefix}***{suffix}";
    }
}
