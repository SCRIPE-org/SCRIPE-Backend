namespace Identity.Application.Commands.Tenant;

/// <summary>
/// URL safety rule for tenant-controlled values rendered on the PUBLIC login page
/// (logo, favicon, terms, privacy). Rejects script-bearing / data / non-https absolute schemes.
/// </summary>
internal static class TenantSettingsUrlRules
{
    /// <summary>
    /// True for an absolute https URL, or for a relative stored-file path that carries no scheme
    /// (e.g. <c>tenant-logos/abc.png</c>). <c>javascript:</c>, <c>data:</c>, <c>vbscript:</c>,
    /// protocol-relative (<c>//host</c>) and plain-http absolute URLs are rejected.
    /// </summary>
    public static bool IsSafePublicUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var trimmed = value.Trim();
        if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.Any(char.IsControl))
            return false;

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absolute))
            return absolute.Scheme == Uri.UriSchemeHttps;

        // No scheme parsed: reject anything that still looks like "scheme:" (e.g. "javascript:x").
        var colon = trimmed.IndexOf(':');
        var firstSlash = trimmed.IndexOf('/');
        return colon < 0 || (firstSlash >= 0 && firstSlash < colon);
    }
}
