namespace Core.Application.Settings;

/// <summary>
/// Configuration settings for the multi-tenancy domain system.
/// Bound from appsettings.json "Tenancy" section.
///
/// PlatformDomain: The base domain for auto-generated tenant subdomains.
///   - e.g. "nexora.com" → tenants get "{code}.nexora.com"
///   - e.g. "nexora.io"  → tenants get "{code}.nexora.io"
///
/// CnameTarget: Where custom domains should point their CNAME record.
///   - e.g. "app.nexora.com" — this is shown in the DNS instructions UI.
/// </summary>
public sealed class TenancySettings
{
    public const string SectionName = "Tenancy";

    /// <summary>
    /// Base domain for auto-generated tenant subdomains.
    /// Default: "nexora.com" → tenants get "{code}.nexora.com".
    /// Change this per deployment (e.g. "nexora.io", "myplatform.dev").
    /// </summary>
    public string PlatformDomain { get; init; } = "nexora.com";

    /// <summary>
    /// CNAME target that custom domains should point to.
    /// Shown in the DNS instructions UI.
    /// Default: "app.nexora.com".
    /// </summary>
    public string CnameTarget { get; init; } = "app.nexora.com";

    /// <summary>
    /// DNS TXT record hostname prefix for domain verification.
    /// e.g. "_nexora-verify" → TXT record: _nexora-verify.{domain}
    /// Change when rebranding (e.g. "_myapp-verify").
    /// </summary>
    public string VerificationPrefix { get; init; } = "_nexora-verify";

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
