namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Defines utility methods and parameters for the Sso Temp Login Data component within the identity, billing, or system layers.
/// </summary>
public class SsoTempLoginData
{
    public string Email { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;
    public string ProviderId { get; set; } = string.Empty;
}
