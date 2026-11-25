using Core.Application.Common;
using Microsoft.AspNetCore.Http;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service for interacting with external SAML Identity Providers (IdP) when SCRIPE acts as a Service Provider (SP).
/// Handles creating AuthnRequests and validating incoming SAML2 Assertions.
/// The SAML <c>RelayState</c> is always an <see cref="IExternalAuthStateStore"/> ticket handle: every
/// security-relevant value (purpose, link target, return origin, AuthnRequest id) stays server-side.
/// </summary>
public interface ISamlClientService
{
    /// <summary>
    /// Creates a SAML AuthnRequest (<see cref="ExternalAuthPurposes.Login"/>) for the identity provider and returns the
    /// absolute HTTP-Redirect-binding URL the browser must be sent to.
    /// </summary>
    /// <param name="providerId">The (decrypted) identity provider ID.</param>
    /// <param name="redirectUri">
    /// Optional absolute frontend URL. Only its origin is used and only when
    /// <see cref="IExternalRedirectUriValidator"/> allows it; otherwise the tenant / platform frontend is used.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    Task<Result<string>> CreateLoginRequestUrlAsync(
        Guid providerId,
        string? redirectUri = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a SAML AuthnRequest with <see cref="ExternalAuthPurposes.Link"/>: after the IdP authenticates the user the
    /// ACS links the asserted identity to <paramref name="linkAdminId"/> (never to an admin chosen by the callback) and
    /// issues no tokens. Callers must have already verified the admin's sudo / re-authentication.
    /// </summary>
    /// <param name="providerId">The (decrypted) identity provider ID.</param>
    /// <param name="linkAdminId">The admin that will receive the external identity.</param>
    /// <param name="linkTenantId">The tenant of that admin (<c>null</c> for platform admins).</param>
    /// <param name="redirectUri">Optional absolute frontend URL (validated like <see cref="CreateLoginRequestUrlAsync"/>).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The absolute IdP redirect-binding URL (use it as the <c>authorizationUrl</c>).</returns>
    Task<Result<string>> CreateLinkRequestUrlAsync(
        Guid providerId,
        Guid linkAdminId,
        Guid? linkTenantId,
        string? redirectUri = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Consumes the RelayState ticket and cryptographically validates an incoming SAML2 Response (signature against the
    /// pinned IdP certificate, audience, validity window, issuer and InResponseTo binding). Never throws for invalid input.
    /// </summary>
    /// <param name="providerId">The identity provider ID the ACS URL was addressed to.</param>
    /// <param name="request">The incoming HTTP POST carrying <c>SAMLResponse</c> and <c>RelayState</c>.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<SamlAssertionResult> ValidateAssertionAsync(
        Guid providerId,
        HttpRequest request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a SAML login AuthnRequest while persisting initiation metadata (<c>returnOrigin</c>,
    /// sanitized <c>returnPath</c>, target tenant, and <c>staySignedIn</c>) inside the state ticket.
    /// </summary>
    Task<Result<string>> CreateLoginRequestUrlWithContextAsync(
        Guid providerId,
        string? redirectUri = null,
        ExternalLoginInitiationContext? context = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a SAML link AuthnRequest while persisting initiation metadata (<c>returnOrigin</c>,
    /// sanitized <c>returnPath</c>) inside the server-side state ticket.
    /// </summary>
    Task<Result<string>> CreateLinkRequestUrlWithContextAsync(
        Guid providerId,
        Guid linkAdminId,
        Guid? linkTenantId,
        string? redirectUri = null,
        ExternalLoginInitiationContext? context = null,
        CancellationToken ct = default
    );
}
