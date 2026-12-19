namespace Identity.Application.Options;

/// <summary>
/// Feature flags and S2S relay settings governing central identity federation
/// across <c>auth.scripe.org</c>, <c>api.scripe.org</c>, and verified tenant custom domains.
/// Bound from <c>Authentication:CentralFederation</c>.
/// </summary>
public sealed class CentralFederationOptions
{
    /// <summary>Configuration section path for central federation options.</summary>
    public const string SectionName = "Authentication:CentralFederation";

    /// <summary>Master switch for central identity federation rollout.</summary>
    public bool Enabled { get; init; }

    /// <summary>Enables canonical <c>GET /api/v1/auth/oidc/callback</c> and server-only PKCE.</summary>
    public bool EnableCentralOidcGetCallback { get; init; }

    /// <summary>Enables atomic SHA-256 <c>ExternalAuthHandoffTicket</c> issuance and redemption.</summary>
    public bool EnableUnifiedHandoffTicket { get; init; }

    /// <summary>Enables dynamic CORS and CSRF verification for active verified tenant domains.</summary>
    public bool EnableDynamicVerifiedDomainCorsAndCsrf { get; init; }

    /// <summary>Enables HMAC-signed Node host custom-domain session relay headers.</summary>
    public bool EnableCustomDomainFirstPartySessionRelay { get; init; }

    /// <summary>Decouples IdP interactive UI URL resolution to <c>OpenIddict:FrontendBaseUrl</c>.</summary>
    public bool DecoupleIdpInteractiveFrontendUrl { get; init; }

    /// <summary>
    /// Reserved native password / passkey centralization flag.
    /// Locked <c>false</c> in all environments per Architecture Decision 2.
    /// </summary>
    public bool EnableCentralNativeAndPasskeyMigration { get; init; }

    /// <summary>
    /// Dedicated HMAC-SHA256 signing secret authenticating Node host custom-domain session relay requests.
    /// Must be sourced from environment variables or a secret manager in non-development environments.
    /// </summary>
    public string? SessionRelayHmacSecret { get; init; }

    /// <summary>Returns true when central OIDC GET callback and server-only PKCE are enabled.</summary>
    public bool IsCentralOidcCallbackActive => Enabled && EnableCentralOidcGetCallback;

    /// <summary>Returns true when unified external auth handoff tickets are enabled.</summary>
    public bool IsUnifiedHandoffActive => Enabled && EnableUnifiedHandoffTicket;
}
