using System.Security.Claims;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace API.Controllers;

/// <summary>
/// OIDC Server endpoints — OpenIddict passthrough controller.
/// Handles /connect/authorize and /connect/token for third-party apps
/// authenticating against NEXORA as their identity provider.
///
/// OpenIddict 7.x handles validation, code generation, and token exchange.
/// This controller only needs to provide the authenticated ClaimsPrincipal.
/// </summary>
[ApiController]
[BelongsToModule("Identity")]
public class OidcServerController : ControllerBase
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IJwtService _jwtService;

    public OidcServerController(
        IOpenIddictApplicationManager applicationManager,
        IJwtService jwtService
    )
    {
        _applicationManager = applicationManager;
        _jwtService = jwtService;
    }

    /// <summary>
    /// Authorization endpoint — handles the authorization code flow.
    /// Third-party apps redirect users here to authenticate.
    /// If the user has a valid JWT session, we auto-approve and return the code.
    /// </summary>
    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    public IActionResult Authorize()
    {
        // If the user is already authenticated (has valid JWT), create OIDC principal
        if (User.Identity?.IsAuthenticated == true)
        {
            var claims = new List<Claim>();

            // Map NEXORA JWT claims to OIDC standard claims
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
            var username =
                User.FindFirst(ClaimTypes.Name)?.Value ?? User.FindFirst("username")?.Value;
            var isAdmin = User.FindFirst("admin")?.Value;
            var tenantId = User.FindFirst("tenantId")?.Value;

            if (userId != null)
                claims.Add(new Claim(OpenIddictConstants.Claims.Subject, userId));
            if (username != null)
                claims.Add(new Claim(OpenIddictConstants.Claims.Name, username));

            // Add NEXORA custom claims
            if (isAdmin != null)
                claims.Add(new Claim("admin", isAdmin));
            if (tenantId != null)
                claims.Add(new Claim("tenant_id", tenantId));

            var identity = new ClaimsIdentity(
                claims,
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );

            var principal = new ClaimsPrincipal(identity);

            return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }

        // User is not authenticated — redirect to login page
        return Challenge();
    }

    /// <summary>
    /// Token endpoint — exchanges authorization codes for tokens.
    /// OpenIddict 7.x handles most of the validation and token generation.
    /// This controller just needs to create the appropriate ClaimsPrincipal.
    /// </summary>
    [HttpPost("~/connect/token")]
    public async Task<IActionResult> Exchange()
    {
        // Try to authenticate using the OpenIddict server scheme
        // This retrieves the claims from the authorization code or refresh token
        var result = await HttpContext.AuthenticateAsync(
            OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
        );

        if (result.Succeeded && result.Principal != null)
        {
            // For authorization_code and refresh_token grants,
            // the principal is already populated by OpenIddict
            return SignIn(
                result.Principal,
                OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        }

        // For client_credentials grant, we need to create a new principal
        // Note: OpenIddict validates the client credentials automatically
        var clientId = Request.Form["client_id"].FirstOrDefault();
        if (!string.IsNullOrEmpty(clientId))
        {
            var application = await _applicationManager.FindByClientIdAsync(clientId);
            if (application != null)
            {
                var displayName = await _applicationManager.GetDisplayNameAsync(application);
                var claims = new List<Claim>
                {
                    new(OpenIddictConstants.Claims.Subject, clientId),
                    new(OpenIddictConstants.Claims.Name, displayName ?? "Service Account"),
                };

                var identity = new ClaimsIdentity(
                    claims,
                    OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
                );

                var principal = new ClaimsPrincipal(identity);
                return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            }
        }

        return Forbid(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
