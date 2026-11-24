namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Temporary cache payload representing an external SSO login pending completion or account linking.
/// </summary>
public class SsoTempLoginData
{
    /// <summary>Gets or sets the email address returned by the external identity provider.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Gets or sets the configured external identity provider name.</summary>
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Gets or sets the external subject key uniquely identifying the user at the provider.</summary>
    public string ProviderKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted identifier of the external identity provider.</summary>
    public string ProviderId { get; set; } = string.Empty;

    /// <summary>Gets or sets the decrypted identity provider id that authenticated the user.</summary>
    public Guid IdentityProviderId { get; set; }

    /// <summary>Gets or sets the admin ids offered in the workspace picker. Only these may be completed with this ticket.</summary>
    public List<Guid> AdminIds { get; set; } = [];

    /// <summary>Gets or sets whether the provider is trusted as an MFA source (<c>IdentityProvider.TrustIdpMfa</c>).</summary>
    public bool TrustIdpMfa { get; set; }

    /// <summary>Gets or sets whether the ID token itself proved MFA (<c>amr</c>/<c>acr</c>).</summary>
    public bool MfaSatisfied { get; set; }

    /// <summary>Gets or sets whether the resulting session should persist.</summary>
    public bool StaySignedIn { get; set; }

    /// <summary>Gets or sets the validated return origin captured at initiation.</summary>
    public string? ReturnOrigin { get; set; }

    /// <summary>Gets or sets the sanitized relative return path captured at initiation.</summary>
    public string? ReturnPath { get; set; }

    /// <summary>Gets or sets the protocol (<c>oidc</c>, <c>oauth2</c>, or <c>saml</c>).</summary>
    public string? Protocol { get; set; }

    /// <summary>Gets or sets an optional pre-resolved target tenant code.</summary>
    public string? TargetTenantCode { get; set; }

    /// <summary>Gets or sets the 43-char base64url SHA-256 browser CSRF binding hash (<c>ASVS V10.2.2</c>).</summary>
    public string? BrowserBindingHash { get; set; }

    /// <summary>
    /// Gets or sets whether verified-domain auto-linking is authorized upon workspace choice
    /// (used exclusively by Global SAML cross-tenant verified-domain matching).
    /// </summary>
    public bool AllowVerifiedDomainAutoLink { get; set; }
}
