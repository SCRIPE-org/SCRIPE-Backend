using Core.Application.Features.Webhooks;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// URL safety rule for tenant-controlled values rendered on the PUBLIC login page
/// (logo, favicon, terms, privacy). Rejects script-bearing / data / non-https absolute schemes
/// as well as loopback, private RFC1918, link-local/cloud metadata, and ULA destinations.
/// </summary>
internal static class TenantSettingsUrlRules
{
    /// <summary>
    /// True for a public absolute https URL (non-loopback, non-private, non-link-local, non-metadata,
    /// without embedded userinfo), or for a relative stored-file path that carries no scheme
    /// (e.g. <c>tenant-logos/abc.png</c>).
    /// </summary>
    public static bool IsSafePublicUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var trimmed = value.Trim();
        if (
            trimmed.StartsWith("//", StringComparison.Ordinal)
            || trimmed.StartsWith("\\\\", StringComparison.Ordinal)
            || trimmed.Any(char.IsControl)
        )
            return false;

        // Handle app-rooted relative paths (e.g. "/assets/tenant/logo.svg") before UriKind.Absolute parsing,
        // because on Unix/Linux a leading '/' parses as an absolute file:// URI.
        if (trimmed.StartsWith('/'))
        {
            if (
                trimmed.StartsWith("/\\", StringComparison.Ordinal)
                || trimmed.Contains("..", StringComparison.Ordinal)
                || trimmed.Contains('\\')
            )
                return false;

            var colonAfterRoot = trimmed.IndexOf(':');
            return colonAfterRoot < 0;
        }

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
            return WebhookUrlPolicy.TryValidate(trimmed, out _);

        // No scheme parsed: reject anything that still looks like "scheme:" (e.g. "javascript:x").
        var colon = trimmed.IndexOf(':');
        var firstSlash = trimmed.IndexOf('/');
        return (colon < 0 || (firstSlash >= 0 && firstSlash < colon))
            && !trimmed.Contains("..", StringComparison.Ordinal);
    }
}
