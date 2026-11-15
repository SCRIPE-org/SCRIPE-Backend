namespace Identity.Application.Abstractions;

/// <summary>
/// Service for OIDC Client operations — initiating SSO login and handling callbacks.
/// </summary>
public interface IOidcClientService
{
    /// <summary>
    /// Generate the authorization URL for an external IdP.
    /// The frontend should redirect the user to this URL.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID.</param>
    /// <param name="callbackUrl">The callback URL to return to after authentication.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Challenge result containing auth URL, code verifier, and state.</returns>
    Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        CancellationToken ct = default
    );

    /// <summary>
    /// Exchange an authorization code for user information.
    /// Called when the user returns from the external IdP.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID.</param>
    /// <param name="authorizationCode">The auth code received from the IdP.</param>
    /// <param name="codeVerifier">The PKCE code verifier from the challenge step.</param>
    /// <param name="callbackUrl">The same callback URL used in the challenge step.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>User information from the external IdP.</returns>
    Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string codeVerifier,
        string callbackUrl,
        CancellationToken ct = default
    );
}
