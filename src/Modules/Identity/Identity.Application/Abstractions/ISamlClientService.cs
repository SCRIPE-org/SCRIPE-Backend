using System.Security.Claims;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Core.Application.Common;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service for interacting with external SAML Identity Providers (IdP) when NEXORA acts as a Service Provider (SP).
/// Handles creating AuthnRequests and validating incoming SAML2 Assertions.
/// </summary>
public interface ISamlClientService
{
    /// <summary>
    /// Creates a SAML AuthnRequest targeting the specified Identity Provider, returning the binding to redirect the user.
    /// </summary>
    /// <param name="provider">The identity provider configuration</param>
    /// <param name="relayState">Optional state to preserve across the SAML flow, typically the returnUrl</param>
    /// <returns>A configured HTTP binding result (e.g., Redirect or Post) to send the user to the IdP</returns>
    Task<Microsoft.AspNetCore.Mvc.IActionResult> CreateLoginRequestAsync(
        IdentityProvider provider,
        string? relayState = null
    );

    /// <summary>
    /// Reads and cryptographically validates an incoming SAML2 Response (Assertion) from an IdP.
    /// Extracts the user's standardized claims (NameID, Email, attributes).
    /// </summary>
    /// <param name="provider">The identity provider configuration to validate against</param>
    /// <param name="request">The incoming HTTP request containing the SAML payload</param>
    /// <returns>The authenticated claims principal and the relay state</returns>
    Task<(ClaimsPrincipal Principal, string? RelayState)> ValidateAssertionAsync(
        IdentityProvider provider,
        HttpRequest request
    );
}
