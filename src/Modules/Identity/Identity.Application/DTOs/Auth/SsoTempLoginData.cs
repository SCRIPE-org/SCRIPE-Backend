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
}
