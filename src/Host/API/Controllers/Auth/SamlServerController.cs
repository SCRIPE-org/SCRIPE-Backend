using System.Security.Claims;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// SAML Server endpoints — SCRIPE as Identity Provider (IdP).
/// Handles incoming AuthnRequests from external Service Providers (SPs)
/// and generates signed SAML Assertions asserting identity.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/saml")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]
public sealed class SamlServerController : ControllerBase
{
    private readonly ISamlServerService _samlServerService;
    private readonly global::Identity.Application.Abstractions.IJwtService _jwtService;
    private readonly ISender _mediator;
    private readonly ITenantUrlResolver _urlResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="SamlServerController"/>.
    /// </summary>
    public SamlServerController(
        ISamlServerService samlServerService,
        global::Identity.Application.Abstractions.IJwtService jwtService,
        ISender mediator,
        ITenantUrlResolver urlResolver
    )
    {
        _samlServerService = samlServerService;
        _jwtService = jwtService;
        _mediator = mediator;
        _urlResolver = urlResolver;
    }

    /// <summary>
    /// Single Sign-On Service (SSO) Endpoint.
    /// External SPs send their SAML AuthnRequest here (HTTP Redirect or POST).
    /// </summary>
    [HttpGet("sso")]
    [HttpPost("sso")]
    public async Task<IActionResult> SingleSignOnService()
    {
        // 1. Extract Issuer (SamlSpEntityId) from incoming request to map to our OAuthApplication
        string? issuer = await _samlServerService.ExtractIssuerAsync(Request);

        if (string.IsNullOrEmpty(issuer))
        {
            return this.BadRequestError("Invalid SAML Request: Missing Issuer");
        }

        var appResult = await _mediator.Send(
            new global::Identity.Application.Queries.OAuthApplication.GetOAuthApplicationBySamlIssuerQuery(
                issuer
            )
        );
        var application = appResult.IsSuccess ? appResult.Value : null;
        if (application == null)
        {
            return this.BadRequestError($"Unregistered SAML SP: {issuer}");
        }

        // 2. Validate Authentication
        if (User.Identity?.IsAuthenticated != true)
        {
            // FRONTEND_URL was read directly from an env var defined nowhere in the
            // codebase, so this always fell back to localhost:3000 -- including in
            // production. Use the same config-driven resolver every other handler in
            // this codebase uses to build a frontend URL (TenancySettings.FrontendBaseUrl).
            // No tenant is known yet at this point in the SSO flow, so GetPlatformUrl is
            // the correct call, not a tenant-specific one.
            var returnUrl = Uri.EscapeDataString(
                $"{Request.Scheme}://{Request.Host}{Request.Path}{Request.QueryString}"
            );
            var loginUrl = _urlResolver.GetPlatformUrl($"login?redirect={returnUrl}");
            return Redirect(loginUrl);
        }

        // 3. Process the fully validated request and generate assertion
        try
        {
            var context = await _samlServerService.ProcessAuthnRequestAsync(application, Request);

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
            var email =
                User.FindFirst(ClaimTypes.Email)?.Value
                ?? User.FindFirst("email")?.Value
                ?? User.FindFirst(ClaimTypes.Name)?.Value;

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(email))
                return Unauthorized();

            var claims = new Dictionary<string, string> { { "email", email } };

            var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
            if (roles.Any())
            {
                claims.Add("roles", string.Join(",", roles));
            }

            var result = await _samlServerService.GenerateAssertionAsync(
                application,
                context,
                email,
                claims
            );
            return result;
        }
        catch (Exception ex)
        {
            return this.BadRequestError(ex.Message);
        }
    }

    /// <summary>
    /// SAML Metadata Endpoint.
    /// External SPs use this XML to automatically configure trust with SCRIPE IdP.
    /// </summary>
    [HttpGet("metadata")]
    [AllowAnonymous]
    public IActionResult Metadata()
    {
        try
        {
            var result = _samlServerService.GetMetadata();
            return result;
        }
        catch (Exception ex)
        {
            return this.BadRequestError(ex.Message);
        }
    }
}
