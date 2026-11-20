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
    /// Extracts the (unvalidated) issuer entity ID from an incoming SAML AuthnRequest. The value is only used to look up
    /// the registered application; it is verified by <see cref="ProcessAuthnRequestAsync"/>.
    /// </summary>
    Task<string?> ExtractIssuerAsync(HttpRequest request);

    /// <summary>
    /// Parses and validates an incoming SAML AuthnRequest from an external Service Provider (OAuthApplication):
    /// the issuer must equal the registered SP entity id, a requested ACS URL must equal the registered ACS URL, and when
    /// the application registered an SP certificate the request signature is mandatory and verified.
    /// </summary>
    /// <param name="application">The registered application configuring the SP.</param>
    /// <param name="request">The incoming HTTP request (Redirect or POST binding) containing the SAML payload.</param>
    /// <returns>A validation context holding the parsed request and relay state, or a validation failure.</returns>
    Task<Result<SamlAuthnRequestContext>> ProcessAuthnRequestAsync(
        OAuthApplication application,
        HttpRequest request
    );

    /// <summary>
    /// Generates a signed SAML2 Response (Assertion) for the authenticated user and creates the HTTP binding
    /// to POST it back to the registered Service Provider's ACS URL (never to a URL taken from the request).
    /// The signing certificate comes from <c>Security:SigningCertificatePfxBase64</c> / <c>Security:SigningCertificatePassword</c>
    /// (Development falls back to a cached self-signed certificate; other environments throw
    /// <see cref="InvalidOperationException"/> with a clear configuration message).
    /// </summary>
    /// <param name="application">The registered application receiving the assertion.</param>
    /// <param name="context">The context from the original parsed request.</param>
    /// <param name="subjectId">The uniquely identifying subject ID of the authenticated user (e.g. Email).</param>
    /// <param name="userClaims">Dictionary of claims to include as SAML Attributes (e.g. email, names).</param>
    /// <returns>A configured HTTP binding result to POST back to the SP.</returns>
    Task<IActionResult> GenerateAssertionAsync(
        OAuthApplication application,
        SamlAuthnRequestContext context,
        string subjectId,
        IDictionary<string, string> userClaims
    );

    /// <summary>
    /// Generates the SAML Identity Provider Metadata XML describing SCRIPE (including the public signing certificate).
    /// External apps use this endpoint to auto-configure trust.
    /// </summary>
    IActionResult GetMetadata();
}
