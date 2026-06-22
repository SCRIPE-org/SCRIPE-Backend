namespace Identity.Application.DTOs.Auth;

public class SsoTempLoginData
{
    public string Email { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public string ProviderKey { get; set; } = string.Empty;
    public string ProviderId { get; set; } = string.Empty;
}
