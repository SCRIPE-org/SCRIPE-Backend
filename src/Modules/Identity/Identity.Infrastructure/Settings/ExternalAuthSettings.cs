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
/// Defines the Google Auth Settings type in the Identity module.
/// </summary>
public sealed class GoogleAuthSettings
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
}

/// <summary>
/// Defines the Facebook Auth Settings type in the Identity module.
/// </summary>
public sealed class FacebookAuthSettings
{
    public string AppId { get; set; } = null!;
    public string AppSecret { get; set; } = null!;
}

/// <summary>
/// Defines the Apple Auth Settings type in the Identity module.
/// </summary>
public sealed class AppleAuthSettings
{
    public string? ClientId { get; set; }
    public string? TeamId { get; set; }
    public string? KeyId { get; set; }
    public string? PrivateKey { get; set; }
}

/// <summary>
/// Defines the Microsoft Auth Settings type in the Identity module.
/// </summary>
public sealed class MicrosoftAuthSettings
{
    public string? ClientId { get; set; }
    public string? TenantId { get; set; }
}
