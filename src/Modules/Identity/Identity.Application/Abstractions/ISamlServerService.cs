using Core.Application.Common;
using Identity.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Identity.Application.Abstractions;

/// <summary>
/// Service for handling SAML Identity Provider (IdP) flows when SCRIPE acts as the IdP for external applications.
/// </summary>
public interface ISamlServerService
{
    /// <summary>
    /// Processes an incoming SAML AuthnRequest from an external Service Provider (OAuthApplication).
    /// </summary>
    Task<string?> ExtractIssuerAsync(HttpRequest request);

    /// <summary>
    /// Processes an incoming SAML AuthnRequest from an external Service Provider (OAuthApplication).
    /// </summary>
    /// <param name="application">The registered application configuring the SP</param>
    /// <param name="request">The incoming HTTP request containing the SAML payload</param>
    /// <returns>A validation context holding the parsed request and any relay state</returns>
    Task<SamlAuthnRequestContext> ProcessAuthnRequestAsync(
        OAuthApplication application,
        HttpRequest request
    );

    /// <summary>
    /// Generates a signed SAML2 Response (Assertion) for the authenticated user and creates the HTTP binding
    /// to POST it back to the external Service Provider's ACS URL.
    /// </summary>
    /// <param name="application">The registered application receiving the assertion</param>
    /// <param name="context">The context from the original parsed request</param>
    /// <param name="subjectId">The uniquely identifying subject ID of the authenticated user (e.g. Email or UserId)</param>
    /// <param name="userClaims">Dictionary of claims to include as SAML Attributes (e.g. Role, TenantId)</param>
    /// <returns>A configured HTTP binding result to POST back to the SP</returns>
    Task<IActionResult> GenerateAssertionAsync(
        OAuthApplication application,
        SamlAuthnRequestContext context,
        string subjectId,
        IDictionary<string, string> userClaims
    );

    /// <summary>
    /// Generates the SAML Identity Provider Metadata XML describing SCRIPE.
    /// External apps use this endpoint to auto-configure trust.
    /// </summary>
    IActionResult GetMetadata();
}

/// <summary>
/// Defines utility methods and parameters for the Saml Authn Request Context component within the identity, billing, or system layers.
/// </summary>
public class SamlAuthnRequestContext
{
    public string Id { get; set; } = string.Empty;
    public string? RelayState { get; set; }
    public string Issuer { get; set; } = string.Empty;
}
