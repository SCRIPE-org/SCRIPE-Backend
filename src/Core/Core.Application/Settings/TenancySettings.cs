namespace Core.Application.Settings;

/// <summary>
/// Configuration settings for the multi-tenancy domain system.
/// Bound from appsettings.json "Tenancy" section.
///
/// PlatformDomain: The base domain for auto-generated tenant subdomains.
///   - e.g. "scripe.com" → tenants get "{code}.scripe.com"
///   - e.g. "scripe.com"  → tenants get "{code}.scripe.com"
///
/// CnameTarget: Where custom domains should point their CNAME record.
///   - e.g. "app.scripe.com" — this is shown in the DNS instructions UI.
/// </summary>
public sealed class TenancySettings
{
    public const string SectionName = "Tenancy";

    /// <summary>
    /// Base domain for auto-generated tenant subdomains.
    /// Default: "scripe.com" → tenants get "{code}.scripe.com".
    /// Change this per deployment (e.g. "scripe.com", "myplatform.dev").
    /// </summary>
    public string PlatformDomain { get; init; } = "scripe.com";

    /// <summary>
    /// CNAME target that custom domains should point to.
    /// Shown in the DNS instructions UI.
    /// Default: "app.scripe.com".
    /// </summary>
    public string CnameTarget { get; init; } = "app.scripe.com";

    /// <summary>
    /// DNS TXT record hostname prefix for domain verification.
    /// e.g. "_scr-verify" → TXT record: _scr-verify.{domain}
    /// Change when rebranding (e.g. "_myapp-verify").
    /// </summary>
    public string VerificationPrefix { get; init; } = "_scr-verify";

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
}
