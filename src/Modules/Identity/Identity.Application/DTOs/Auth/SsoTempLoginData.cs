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
}
