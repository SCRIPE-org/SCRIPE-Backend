namespace Identity.Infrastructure.Settings;

/// <summary>
/// Microsoft Entra ID (Azure AD) OAuth provider settings.
/// </summary>
public sealed class MicrosoftAuthSettings
{
    /// <summary>
    /// Microsoft application (client) identifier.
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Microsoft Entra directory (tenant) identifier.
    /// </summary>
    public string? TenantId { get; set; }
}
