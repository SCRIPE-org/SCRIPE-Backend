namespace Identity.Infrastructure.Settings;

/// <summary>
/// External OAuth provider configuration settings.
/// </summary>
public sealed class ExternalAuthSettings
{
    public const string SectionName = "ExternalAuth";

    public GoogleAuthSettings? Google { get; set; }
    public FacebookAuthSettings? Facebook { get; set; }
    public AppleAuthSettings? Apple { get; set; }
    public MicrosoftAuthSettings? Microsoft { get; set; }
}

/// <summary>
/// Defines utility methods and parameters for the Google Auth Settings component within the identity, billing, or system layers.
/// </summary>
public sealed class GoogleAuthSettings
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
}

/// <summary>
/// Defines utility methods and parameters for the Facebook Auth Settings component within the identity, billing, or system layers.
/// </summary>
public sealed class FacebookAuthSettings
{
    public string AppId { get; set; } = null!;
    public string AppSecret { get; set; } = null!;
}

/// <summary>
/// Defines utility methods and parameters for the Apple Auth Settings component within the identity, billing, or system layers.
/// </summary>
public sealed class AppleAuthSettings
{
    public string? ClientId { get; set; }
    public string? TeamId { get; set; }
    public string? KeyId { get; set; }
    public string? PrivateKey { get; set; }
}

/// <summary>
/// Defines utility methods and parameters for the Microsoft Auth Settings component within the identity, billing, or system layers.
/// </summary>
public sealed class MicrosoftAuthSettings
{
    public string? ClientId { get; set; }
    public string? TenantId { get; set; }
}
