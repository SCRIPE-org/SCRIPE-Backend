namespace Identity.Infrastructure.Settings;

/// <summary>
/// External OAuth provider configuration settings.
/// </summary>
public sealed class ExternalAuthSettings
{
    /// <summary>
    /// Configuration section name (<c>ExternalAuth</c>).
    /// </summary>
    public const string SectionName = "ExternalAuth";

    /// <summary>
    /// Google OAuth provider configuration.
    /// </summary>
    public GoogleAuthSettings? Google { get; set; }

    /// <summary>
    /// Facebook OAuth provider configuration.
    /// </summary>
    public FacebookAuthSettings? Facebook { get; set; }

    /// <summary>
    /// Apple OAuth provider configuration.
    /// </summary>
    public AppleAuthSettings? Apple { get; set; }

    /// <summary>
    /// Microsoft OAuth provider configuration.
    /// </summary>
    public MicrosoftAuthSettings? Microsoft { get; set; }
}
