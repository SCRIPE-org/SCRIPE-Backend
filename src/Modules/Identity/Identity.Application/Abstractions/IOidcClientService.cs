namespace Identity.Application.Abstractions;

/// <summary>
/// Service for OIDC / OAuth2 Client operations — initiating SSO login (or account linking) and handling callbacks.
/// All security-relevant flow state (nonce, PKCE verifier, purpose, link target, redirect URI) is kept server-side in an
/// <see cref="ExternalAuthStateTicket"/>; the browser only carries the opaque <c>state</c> handle.
/// </summary>
public interface IOidcClientService
{
    /// <summary>
    /// Generate the authorization URL for an external IdP.
    /// The frontend should redirect the user to this URL.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID.</param>
    /// <param name="callbackUrl">The callback URL to return to after authentication. Must pass <see cref="IExternalRedirectUriValidator"/> unless the provider pins its own <c>RedirectUri</c>.</param>
    /// <param name="purpose"><see cref="ExternalAuthPurposes.Login"/> (default) or <see cref="ExternalAuthPurposes.Link"/>. Never client-controlled: only server code (e.g. the Sudo-gated link initiator) may pass <c>link</c>.</param>
    /// <param name="linkAdminId">Required for <see cref="ExternalAuthPurposes.Link"/>: the admin that receives the link.</param>
    /// <param name="linkTenantId">For <see cref="ExternalAuthPurposes.Link"/>: that admin's tenant (null for platform admins).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Challenge result containing auth URL, code verifier (informational), and state.</returns>
    Task<OidcChallengeResult> CreateChallengeAsync(
        Guid identityProviderId,
        string callbackUrl,
        string purpose = ExternalAuthPurposes.Login,
        Guid? linkAdminId = null,
        Guid? linkTenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Exchange an authorization code for user information.
    /// Called when the user returns from the external IdP. Consumes (single-use) and cryptographically verifies
    /// the server-side state ticket: provider, protocol, redirect URI, PKCE verifier and OIDC nonce.
    /// </summary>
    /// <param name="identityProviderId">The configured IdentityProvider ID.</param>
    /// <param name="authorizationCode">The auth code received from the IdP.</param>
    /// <param name="state">The opaque state handle returned by <see cref="CreateChallengeAsync"/>.</param>
    /// <param name="callbackUrl">The same callback URL used in the challenge step.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>User information (including purpose and link target from the ticket) from the external IdP.</returns>
    Task<OidcUserInfo> HandleCallbackAsync(
        Guid identityProviderId,
        string authorizationCode,
        string state,
        string callbackUrl,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates an authorization challenge while persisting central federation initiation metadata
    /// (<c>returnOrigin</c>, sanitized <c>returnPath</c>, target tenant, and <c>staySignedIn</c>)
    /// inside the server-side <see cref="ExternalAuthStateTicket"/> (<c>GAP-01</c>, <c>SEC-FED-01</c>).
    /// </summary>
    Task<OidcChallengeResult> CreateChallengeWithContextAsync(
        Guid identityProviderId,
        string callbackUrl,
        ExternalLoginInitiationContext? context = null,
        string purpose = ExternalAuthPurposes.Login,
        Guid? linkAdminId = null,
        Guid? linkTenantId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Consumes a single-use server state ticket on central <c>GET /api/v1/auth/oidc/callback</c>
    /// without trusting client-supplied provider IDs, redirect URIs, or PKCE verifiers (<c>GAP-01</c>).
    /// </summary>
    Task<OidcUserInfo> HandleCentralCallbackAsync(
        string authorizationCode,
        string state,
        CancellationToken ct = default
    );

    /// <summary>
    /// Consumes a single-use server state ticket on central <c>GET /api/v1/auth/oidc/callback</c>
    /// and enforces constant-time <c>ApiTxNonceHash</c> verification against the API transaction cookie.
    /// </summary>
    Task<OidcUserInfo> HandleCentralCallbackAsync(
        string authorizationCode,
        string state,
        string? presentedApiTxNonce,
        CancellationToken ct = default
    ) => HandleCentralCallbackAsync(authorizationCode, state, ct);
}
