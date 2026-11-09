using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Passwordless magic-link authentication endpoints.
///
/// Flow:
///   1. POST /request  â†’ Generate token, send email (always 200, enumeration-safe).
///   2. User clicks link in email â†’ browser hits /verify with the raw token.
///   3. POST /verify   â†’ Validate hash, issue JWT (same shape as password login).
///
/// Rate limits align with security-policy.md Â§3:
///   Request: 3 / 15 min per email (same as password-reset).
///   Verify:  5 / 15 min (brute-force protection, but tokens expire in 10 min anyway).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/magic-link")]
[BelongsToModule("Auth")]
public class MagicLinkController : ControllerBase
{
    private readonly ISender _mediator;

    public MagicLinkController(ISender mediator) => _mediator = mediator;

    /// <summary>
    /// Request a magic-link sign-in email. Always returns 200 (enumeration-safe).
    /// </summary>
    [HttpPost("request")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RequestMagicLink(
        [FromBody] MagicLinkRequestBody body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new RequestMagicLinkLoginCommand(body.Email, body.TenantId),
            ct
        );

        // Always 200 — never reveal whether the account exists
        return Ok(new { sent = true });
    }

    /// <summary>
    /// Verify a magic-link token and issue a JWT session on success.
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> VerifyMagicLink(
        [FromBody] MagicLinkVerifyBody body,
        CancellationToken ct
    )
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new VerifyMagicLinkLoginCommand(body.Token, body.TenantId, body.DeviceInfo, ip),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        // Return the full auth response — CookieAuthMiddleware intercepts the body,
        // moves refreshToken into the httpOnly scr_refresh_token cookie, and strips it
        // from the response body. Same pattern as AdminAuthController.Login.
        var response = result.Value;

        return Ok(
            new
            {
                accessToken = response.AccessToken,
                refreshToken = response.RefreshToken,
                expiresAt = response.ExpiresAt,
                mustChangePassword = response.MustChangePassword,
                defaultRedirectPath = response.DefaultRedirectPath,
                userProfile = response.UserProfile,
                requiresWorkspaceSelection = response.RequiresWorkspaceSelection,
                availableWorkspaces = response.AvailableWorkspaces,
            }
        );
    }
}

/// <summary>
/// Represents the MagicLinkRequestBody type.
/// </summary>
public sealed record MagicLinkRequestBody(string Email, string? TenantId = null);

/// <summary>
/// Represents the MagicLinkVerifyBody type.
/// </summary>
public sealed record MagicLinkVerifyBody(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null
);
