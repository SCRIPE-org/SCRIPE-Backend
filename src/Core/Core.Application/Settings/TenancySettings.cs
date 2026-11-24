namespace Core.Application.Settings;

/// <summary>
/// Configuration settings for the multi-tenancy domain system.
/// Bound from appsettings.json "Tenancy" section.
///
/// PlatformDomain: The base domain for auto-generated tenant subdomains.
///   - e.g. "scripe.org" → tenants get "{code}.scripe.org"
///   - e.g. "scripe.org"  → tenants get "{code}.scripe.org"
///
/// CnameTarget: Where custom domains should point their CNAME record.
///   - e.g. "admin.scripe.org" — this is shown in the DNS instructions UI.
/// </summary>
public sealed class TenancySettings
{
    public const string SectionName = "Tenancy";

    /// <summary>
    /// Base domain for auto-generated tenant subdomains.
    /// Default: "scripe.org" → tenants get "{code}.scripe.org".
    /// Change this per deployment (e.g. "scripe.org", "myplatform.dev").
    /// </summary>
    public string PlatformDomain { get; init; } = "admin.scripe.org";

    /// <summary>
    /// CNAME target that custom domains should point to.
    /// Shown in the DNS instructions UI.
    /// Default: "admin.scripe.org".
    /// </summary>
    public string CnameTarget { get; init; } = "admin.scripe.org";

    /// <summary>
    /// DNS TXT record hostname prefix for domain verification.
    /// e.g. "_scripe-verify" → TXT record: _scripe-verify.{domain}
    /// Change when rebranding (e.g. "_myapp-verify").
    /// </summary>
    public string VerificationPrefix { get; init; } = "_scripe-verify";

    /// <summary>
    /// Prefix for verification tokens.
    /// e.g. "nxr_" → token: nxr_abc123...
    /// Change when rebranding (e.g. "myapp_").
    /// </summary>
    public string TokenPrefix { get; init; } = "nxr_";

    /// <summary>
    /// Frontend base URL used for building account setup links,
    /// password reset URLs, and payment return URLs.
    /// Default: "http://localhost:3000".
    /// </summary>
    public string FrontendBaseUrl { get; init; } = "http://localhost:3000";

    /// <summary>
    /// Development frontend base URL used when running in Development environment.
    /// Default: "http://localhost:3000".
    /// </summary>
    public string DevFrontendBaseUrl { get; init; } = "http://localhost:3000";

    /// <summary>
    /// Canonical central auth UI base URL (e.g. "https://auth.scripe.org") used for workspace/MFA
    /// continuation routes (<c>/sso/continue</c>). Falls back to <see cref="FrontendBaseUrl"/> when unset.
    /// </summary>
    public string? AuthBaseUrl { get; init; }

    /// <summary>
    /// Resolves the canonical trimmed base URL for central auth continuation UI routes.
    /// </summary>
    public string GetEffectiveAuthBaseUrl() =>
        (string.IsNullOrWhiteSpace(AuthBaseUrl) ? FrontendBaseUrl : AuthBaseUrl).TrimEnd('/');
}
