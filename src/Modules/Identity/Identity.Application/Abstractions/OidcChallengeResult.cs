namespace Identity.Application.Abstractions;

/// <summary>
/// Result of an OIDC Client challenge operation.
/// Contains the authorization URL to redirect the user to.
/// </summary>
public class OidcChallengeResult
{
    /// <summary>
    /// The full authorization URL to redirect the user to the external IdP.
    /// </summary>
    public required string AuthorizationUrl { get; init; }

    /// <summary>
    /// The PKCE code verifier. Populated only when server-only central callback mode is disabled.
    /// Null when <c>Authentication:CentralFederation:EnableCentralOidcGetCallback</c> is enabled (<c>SEC-FED-01</c>).
    /// </summary>
    public string? CodeVerifier { get; init; }

    /// <summary>
    /// Anti-CSRF state parameter. Must be validated on callback.
    /// </summary>
    public required string State { get; init; }
}
