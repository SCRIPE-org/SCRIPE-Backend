namespace Identity.Infrastructure.Settings;

/// <summary>
/// Google OAuth provider client settings.
/// </summary>
public sealed class GoogleAuthSettings
{
    /// <summary>
    /// Google OAuth client identifier.
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Google OAuth client secret.
    /// </summary>
    public string? ClientSecret { get; set; }
}
