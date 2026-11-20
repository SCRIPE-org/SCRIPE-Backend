namespace Identity.Infrastructure.Services;

/// <summary>
/// Configuration options bound to the <c>WebAuthn</c> section for FIDO2 passkey ceremonies.
/// </summary>
public sealed class WebAuthnOptions
{
    /// <summary>
    /// Configuration section name (<c>WebAuthn</c>).
    /// </summary>
    public const string SectionName = "WebAuthn";

    /// <summary>
    /// Relying Party domain identifier.
    /// </summary>
    public string RpId { get; set; } = "localhost";

    /// <summary>
    /// Optional list of explicitly permitted Relying Party identifiers.
    /// </summary>
    public List<string> AllowedRpIds { get; set; } = new();

    /// <summary>
    /// Human-readable Relying Party display name.
    /// </summary>
    public string RpName { get; set; } = "SCRIPE";

    /// <summary>
    /// Primary allowed WebAuthn origin URL.
    /// </summary>
    public string Origin { get; set; } = "https://localhost:3000";

    /// <summary>
    /// Explicit WebAuthn origin allowlist (scheme + host + optional port).
    /// </summary>
    public List<string> AllowedOrigins { get; set; } = new();

    /// <summary>
    /// Additional configured WebAuthn origin URLs bound from configuration.
    /// </summary>
    public List<string> Origins { get; set; } = new();

    /// <summary>
    /// Ceremony timeout in milliseconds.
    /// </summary>
    public int Timeout { get; set; } = 60000;

    /// <summary>
    /// Server-side WebAuthn challenge lifetime in seconds (default 5 minutes / 300s).
    /// </summary>
    public int ChallengeTtlSeconds { get; set; } = 300;

    /// <summary>
    /// WebAuthn attestation conveyance preference.
    /// </summary>
    public string Attestation { get; set; } = "none";

    /// <summary>
    /// Authenticator user verification requirement.
    /// </summary>
    public string UserVerification { get; set; } = "preferred";
}
