using System.Text.RegularExpressions;

namespace Core.Application.Emails;

/// <summary>
/// Centralized email security policies shared across Core, Identity, and Communication:
/// single-use token template exclusion lists, sensitive credential key detection,
/// strict HTTP(S) URL validation, and RFC-5322 display-name/attachment header sanitization.
/// </summary>
public static partial class EmailSecurityPolicies
{
    /// <summary>
    /// Template keys carrying single-use credentials (OTP, password reset, magic link,
    /// email verification, account setup, or invitation tokens) across PascalCase, kebab-case,
    /// and snake_case naming conventions. Messages matching these keys must never be
    /// automatically retried or manually resent.
    /// </summary>
    public static readonly IReadOnlySet<string> OneTimeTokenTemplateKeys = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "password-reset",
        "password_reset",
        "PasswordReset",
        "PasswordResetMagicLink",
        "password-reset-magic-link",
        "password_reset_magic_link",
        "email-verification",
        "email_verification",
        "EmailVerification",
        "SignupVerification",
        "signup-verification",
        "signup_verification",
        "two-factor-code",
        "two_factor_code",
        "TwoFactorCode",
        "magic-link",
        "magic_link",
        "MagicLinkLogin",
        "magic-link-login",
        "magic_link_login",
        "account-setup",
        "account_setup",
        "AccountSetup",
        "invitation-email",
        "invitation_email",
        "InvitationEmail",
    };

    /// <summary>
    /// Template placeholder keys that may hold secrets, one-time tokens, or credentials
    /// and must always be redacted in diagnostic and development fallback logs.
    /// </summary>
    public static readonly IReadOnlyList<string> SensitiveTemplateKeys =
    [
        "Code",
        "OtpCode",
        "ResetLink",
        "ResetUrl",
        "SetupUrl",
        "MagicLinkUrl",
        "ResetGrantToken",
        "FinalizeUrl",
        "VerificationUrl",
        "VerifyUrl",
        "Token",
        "InviteUrl",
        "Password",
        "TempPassword",
        "QrCodeDataUri",
        "ManualEntryKey",
        "RecoveryCode",
    ];

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="templateKey"/> represents a
    /// single-use token or credential email that must never be retried or resent.
    /// </summary>
    public static bool IsOneTimeTokenTemplate(string? templateKey) =>
        !string.IsNullOrWhiteSpace(templateKey)
        && OneTimeTokenTemplateKeys.Contains(templateKey.Trim());

    /// <summary>
    /// Returns <see langword="true"/> when any known sensitive placeholder key is populated.
    /// </summary>
    public static bool HasSensitiveTemplateData(IDictionary<string, string>? templateData)
    {
        if (templateData is null || templateData.Count == 0)
            return false;

        foreach (var key in SensitiveTemplateKeys)
        {
            if (templateData.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Validates that <paramref name="url"/> is an absolute <c>http://</c> or <c>https://</c> URL
    /// free of control characters, returning <paramref name="fallback"/> for unsafe schemes such as
    /// <c>javascript:</c>, <c>data:</c>, <c>vbscript:</c>, or <c>file:</c>.
    /// </summary>
    public static string SafeHttpUrl(string? url, string fallback = "#")
    {
        if (string.IsNullOrWhiteSpace(url))
            return fallback;

        var trimmed = url.Trim();
        if (HasControlCharacters(trimmed))
            return fallback;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return fallback;

        if (
            !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
        )
        {
            return fallback;
        }

        return string.IsNullOrWhiteSpace(uri.Host) ? fallback : trimmed;
    }

    /// <summary>
    /// Validates an action link that may be either an absolute <c>http(s)://</c> URL or a
    /// safe relative path starting with a single <c>/</c> (resolved against
    /// <paramref name="baseUrl"/> when supplied). Returns <see langword="null"/> if unsafe.
    /// </summary>
    public static string? SafeActionUrl(string? url, string? baseUrl = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var trimmed = url.Trim();
        if (HasControlCharacters(trimmed))
            return null;

        var safeAbsolute = SafeHttpUrl(trimmed, string.Empty);
        if (!string.IsNullOrEmpty(safeAbsolute))
            return safeAbsolute;

        // Safe single-leading-slash relative path (reject protocol-relative "//..." and backslashes)
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//") && !trimmed.Contains('\\'))
        {
            var safeBase = SafeHttpUrl(baseUrl, string.Empty).TrimEnd('/');
            return string.IsNullOrEmpty(safeBase) ? null : $"{safeBase}{trimmed}";
        }

        return null;
    }

    /// <summary>
    /// Validates a base64-encoded PNG data URI for inline QR rendering.
    /// </summary>
    public static bool IsSafePngDataUri(string? dataUri)
    {
        if (string.IsNullOrWhiteSpace(dataUri) || dataUri.Length > 200_000)
            return false;

        return PngDataUriRegex().IsMatch(dataUri.Trim());
    }

    /// <summary>
    /// Sanitizes an RFC-5322 display name by stripping CR/LF/control chars and address delimiter
    /// characters (<c>&lt;</c>, <c>&gt;</c>, <c>"</c>, <c>,</c>, <c>;</c>, <c>\</c>).
    /// </summary>
    public static string SanitizeDisplayName(string? displayName)
    {
        var singleLine = EmailHeaderSanitizer.Sanitize(displayName);
        if (string.IsNullOrEmpty(singleLine))
            return string.Empty;

        var cleaned = DisplayNameDelimitersRegex().Replace(singleLine, " ");
        return MultiSpaceRegex().Replace(cleaned, " ").Trim();
    }

    /// <summary>
    /// Sanitizes an outbound attachment filename to a single safe filename without path separators,
    /// quotes, semicolons, or control characters.
    /// </summary>
    public static string SanitizeAttachmentFileName(string? fileName)
    {
        var singleLine = EmailHeaderSanitizer.Sanitize(fileName);
        if (string.IsNullOrWhiteSpace(singleLine))
            return "attachment";

        var nameOnly = Path.GetFileName(singleLine.Replace('\\', '/'));
        var cleaned = AttachmentMetaInvalidRegex().Replace(nameOnly, "_").Trim();
        return string.IsNullOrWhiteSpace(cleaned) || cleaned is "." or ".."
            ? "attachment"
            : cleaned;
    }

    /// <summary>
    /// Sanitizes an outbound attachment MIME content type, falling back to
    /// <c>application/octet-stream</c> when malformed or containing parameter/header injection.
    /// </summary>
    public static string SanitizeContentType(string? contentType)
    {
        var singleLine = EmailHeaderSanitizer.Sanitize(contentType);
        if (string.IsNullOrWhiteSpace(singleLine))
            return "application/octet-stream";

        var mediaType = singleLine.Split(';', 2)[0].Trim();
        return ValidMimeTypeRegex().IsMatch(mediaType)
            ? mediaType
            : "application/octet-stream";
    }

    private static bool HasControlCharacters(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
                return true;
        }
        return false;
    }

    [GeneratedRegex(@"^data:image/png;base64,[A-Za-z0-9+/=]+$", RegexOptions.CultureInvariant)]
    private static partial Regex PngDataUriRegex();

    [GeneratedRegex(@"[<>""\\,;]+", RegexOptions.CultureInvariant)]
    private static partial Regex DisplayNameDelimitersRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"[\""\\/:;*?<>|]+", RegexOptions.CultureInvariant)]
    private static partial Regex AttachmentMetaInvalidRegex();

    [GeneratedRegex(@"^[a-zA-Z0-9!#$&^_.+-]+/[a-zA-Z0-9!#$&^_.+-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidMimeTypeRegex();
}
