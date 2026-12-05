namespace Core.Application.Emails;

/// <summary>
/// Strict allowlist policy for email attachment paths across command validation,
/// persistence, and background worker loading. Prevents arbitrary local file reads,
/// path traversal, cross-scheme reads, and unbounded attachment payloads.
/// </summary>
public static class EmailAttachmentPathPolicy
{
    public const int MaxAttachmentsPerEmail = 10;
    public const long MaxAttachmentBytes = 10 * 1024 * 1024; // 10 MB
    public const string AttachmentScheme = "email-attachments";
    public const string LocalRequestPrefix = "/api/files/email-attachments/";

    public static readonly IReadOnlySet<string> AllowedExtensions = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ".pdf",
        ".doc",
        ".docx",
        ".xls",
        ".xlsx",
        ".png",
        ".jpg",
        ".jpeg",
    };

    /// <summary>
    /// Validates that <paramref name="rawUrl"/> strictly references a single safe filename inside
    /// the <c>email-attachments</c> container/scheme with an allowlisted extension.
    /// </summary>
    public static bool TryNormalizeAttachmentUrl(
        string? rawUrl,
        out string normalizedUrl,
        out string fileName
    )
    {
        normalizedUrl = string.Empty;
        fileName = string.Empty;

        if (string.IsNullOrWhiteSpace(rawUrl))
            return false;

        var trimmed = rawUrl.Trim();
        if (
            trimmed.Length > 500
            || trimmed.Contains(',')
            || trimmed.Contains('\\')
            || trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.Any(char.IsControl)
        )
        {
            return false;
        }

        // Case 1: Absolute cloud storage URL (must end with /email-attachments/<singleFileName>, no query/fragment)
        if (
            trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment)
                || string.IsNullOrWhiteSpace(uri.Host)
            )
            {
                return false;
            }

            var unescapedPath = Uri.UnescapeDataString(uri.AbsolutePath);
            if (
                unescapedPath.Contains("..", StringComparison.Ordinal)
                || unescapedPath.Contains('\\')
                || unescapedPath.Any(char.IsControl)
            )
            {
                return false;
            }

            var segments = unescapedPath
                .Trim('/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries);
            // Expect either [email-attachments, file] or [bucket, email-attachments, file]
            if (segments.Length is < 2 or > 3)
                return false;

            var containerSegment = segments[^2];
            var candidateFile = segments[^1];
            if (
                !containerSegment.Equals(AttachmentScheme, StringComparison.OrdinalIgnoreCase)
                && !containerSegment.EndsWith(
                    "-" + AttachmentScheme,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return false;
            }

            if (!IsSafeAttachmentFileName(candidateFile))
                return false;

            normalizedUrl = trimmed;
            fileName = candidateFile;
            return true;
        }

        // Case 2: Local request path (/api/files/email-attachments/<singleFileName>)
        var normalizedLocal = trimmed.StartsWith('/') ? trimmed : "/" + trimmed;
        if (!normalizedLocal.StartsWith(LocalRequestPrefix, StringComparison.OrdinalIgnoreCase))
            return false;

        var localFileName = normalizedLocal[LocalRequestPrefix.Length..];
        if (!IsSafeAttachmentFileName(localFileName))
            return false;

        normalizedUrl = LocalRequestPrefix + localFileName;
        fileName = localFileName;
        return true;
    }

    private static bool IsSafeAttachmentFileName(string candidate)
    {
        if (
            string.IsNullOrWhiteSpace(candidate)
            || candidate.Length > 200
            || candidate is "." or ".."
            || candidate.Contains('/')
            || candidate.Contains('\\')
            || candidate.Contains(':')
            || candidate.Contains('?')
            || candidate.Contains('#')
            || candidate.Contains('%')
            || candidate.Contains("..", StringComparison.Ordinal)
            || candidate.Any(char.IsControl)
        )
        {
            return false;
        }

        if (candidate.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;

        var ext = Path.GetExtension(candidate);
        return !string.IsNullOrEmpty(ext) && AllowedExtensions.Contains(ext);
    }
}
