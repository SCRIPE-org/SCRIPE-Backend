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
    /// The PKCE code verifier. Must be stored in the session and sent back on callback.
    /// </summary>
    public required string CodeVerifier { get; init; }

    /// <summary>
    /// Anti-CSRF state parameter. Must be validated on callback.
    /// </summary>
    public required string State { get; init; }
}
