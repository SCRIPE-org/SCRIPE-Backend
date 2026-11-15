namespace Identity.Infrastructure.Settings;

/// <summary>
/// Facebook OAuth provider application settings.
/// </summary>
public sealed class FacebookAuthSettings
{
    /// <summary>
    /// Facebook application identifier.
    /// </summary>
    public string AppId { get; set; } = null!;

    /// <summary>
    /// Facebook application secret.
    /// </summary>
    public string AppSecret { get; set; } = null!;
}
