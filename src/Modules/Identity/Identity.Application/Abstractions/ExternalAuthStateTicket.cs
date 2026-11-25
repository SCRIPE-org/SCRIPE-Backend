namespace Identity.Application.Abstractions;

/// <summary>
/// Server-side anti-CSRF / anti-replay ticket created when a federated sign-in (OIDC, OAuth2 or SAML)
/// is initiated and consumed (single use) when the external IdP redirects back.
/// The caller-supplied <c>state</c> is only an opaque lookup handle — every security-relevant
/// value (nonce, PKCE verifier, purpose, link target, redirect URI) lives here, never in the browser.
/// </summary>
public sealed class ExternalAuthStateTicket
{
    /// <summary>Protocol that created the ticket: <c>oidc</c>, <c>oauth2</c> or <c>saml</c>.</summary>
    public string Protocol { get; set; } = "oidc";

    /// <summary>The identity provider the flow was started against.</summary>
    public Guid IdentityProviderId { get; set; }

    /// <summary><see cref="ExternalAuthPurposes.Login"/> or <see cref="ExternalAuthPurposes.Link"/>.</summary>
    public string Purpose { get; set; } = ExternalAuthPurposes.Login;

    /// <summary>OIDC nonce expected inside the ID token (OIDC only).</summary>
    public string? Nonce { get; set; }

    /// <summary>PKCE code verifier (OIDC / OAuth2 only).</summary>
    public string? CodeVerifier { get; set; }

    /// <summary>Redirect / callback URI used for the authorization request. Must be re-presented unchanged.</summary>
    public string? RedirectUri { get; set; }

    /// <summary>For <see cref="ExternalAuthPurposes.Link"/>: the admin that will receive the link.</summary>
    public Guid? LinkAdminId { get; set; }

    /// <summary>For <see cref="ExternalAuthPurposes.Link"/>: the tenant of that admin (null for platform admins).</summary>
    public Guid? LinkTenantId { get; set; }

    /// <summary>
    /// Free-form, non-security-relevant data the initiating controller wants back after the callback
    /// (for example the SAML/OIDC post-login frontend origin that was validated at initiation time).
    /// </summary>
    public string? ReturnOrigin { get; set; }

    /// <summary>Sanitized relative return path within <see cref="ReturnOrigin"/> (<c>GAP-04</c>).</summary>
    public string? ReturnPath { get; set; }

    /// <summary>Optional target tenant ID captured from the originating workspace.</summary>
    public Guid? TargetTenantId { get; set; }

    /// <summary>Optional target tenant code captured from the originating workspace.</summary>
    public string? TargetTenantCode { get; set; }

    /// <summary>Persistent session preference persisted across external IdP round-trip.</summary>
    public bool StaySignedIn { get; set; }

    /// <summary>Expected principal type (<c>admin</c> or <c>user</c>).</summary>
    public string? ExpectedPrincipalType { get; set; }

    /// <summary>43-char base64url SHA-256 binding hash of the browser-held SSO nonce (<c>ASVS V10.2.2</c>).</summary>
    public string? BrowserBindingHash { get; set; }

    /// <summary>43-char base64url SHA-256 hash of the top-level <c>/oidc/start</c> API transaction cookie.</summary>
    public string? ApiTxNonceHash { get; set; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
