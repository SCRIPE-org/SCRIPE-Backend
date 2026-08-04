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

/// <summary>
/// Information about a user obtained from an external OIDC provider.
/// </summary>
public class OidcUserInfo
{
    /// <summary>
    /// The user's unique identifier at the provider (the "sub" claim).
    /// </summary>
    public required string Subject { get; init; }

    /// <summary>
    /// The user's email address.
    /// </summary>
    public string? Email { get; init; }

    /// <summary>
    /// The user's display name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The provider name (slug) that authenticated this user.
    /// </summary>
    public required string ProviderName { get; init; }

    /// <summary>
    /// The IdentityProvider configuration ID used.
    /// </summary>
    public required Guid IdentityProviderId { get; init; }

    /// <summary>
    /// The tenant that registered this Identity Provider, or null for a system-wide
    /// (platform-managed) provider. Used to scope account auto-linking to the
    /// registering tenant — a tenant-registered custom IdP must never resolve to an
    /// account outside its own tenant. See SCRIPE_System_Recovery_Master_Ledger.md SF-1.
    /// </summary>
    public Guid? TenantId { get; init; }
}

/// <summary>
/// Service for OIDC Client operations — initiating SSO login and handling callbacks.
/// </summary>
public interface IOidcClientService
{
    /// <summary>
    /// Generate the authorization URL for an external IdP.
    /// The frontend should redirect the user to this URL.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID</param>
    /// <param name="callbackUrl">The callback URL to return to after authentication</param>
    /// <returns>Challenge result containing auth URL, code verifier, and state</returns>
    Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        CancellationToken ct = default
    );

    /// <summary>
    /// Exchange an authorization code for user information.
    /// Called when the user returns from the external IdP.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID</param>
    /// <param name="authorizationCode">The auth code received from the IdP</param>
    /// <param name="codeVerifier">The PKCE code verifier from the challenge step</param>
    /// <param name="callbackUrl">The same callback URL used in the challenge step</param>
    /// <returns>User information from the external IdP</returns>
    Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string codeVerifier,
        string callbackUrl,
        CancellationToken ct = default
    );
}
