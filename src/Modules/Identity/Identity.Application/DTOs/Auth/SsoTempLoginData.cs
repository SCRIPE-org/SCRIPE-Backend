namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Defines the Sso Temp Login Data type in the Identity module.
/// </summary>
public class SsoTempLoginData
{
    public string Email { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;
    public string ProviderId { get; set; } = string.Empty;
}
