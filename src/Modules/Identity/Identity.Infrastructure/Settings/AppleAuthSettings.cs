namespace Identity.Infrastructure.Settings;

/// <summary>
/// Sign in with Apple OAuth provider settings.
/// </summary>
public sealed class AppleAuthSettings
{
    /// <summary>
    /// Apple Services ID (client identifier).
    /// </summary>
    public string? ClientId { get; set; }

    /// <summary>
    /// Apple Developer Team identifier.
    /// </summary>
    public string? TeamId { get; set; }

    /// <summary>
    /// Apple signing key identifier.
    /// </summary>
    public string? KeyId { get; set; }

    /// <summary>
    /// Apple EC private key (PEM content) used to generate client secrets.
    /// </summary>
    public string? PrivateKey { get; set; }
}
