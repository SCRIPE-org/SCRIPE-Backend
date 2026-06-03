using Asp.Versioning;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Passwordless magic-link authentication endpoints.
///
/// Flow:
///   1. POST /request  → Generate token, send email (always 200, enumeration-safe).
///   2. User clicks link in email → browser hits /verify with the raw token.
///   3. POST /verify   → Validate hash, issue JWT (same shape as password login).
///
/// Rate limits align with security-policy.md §3:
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
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new RequestMagicLinkLoginCommand(body.Email, body.TenantId),
            ct);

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
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _mediator.Send(
            new VerifyMagicLinkLoginCommand(
                body.Token,
                body.TenantId,
                body.DeviceInfo,
                ip),
            ct);

        if (!result.IsSuccess)
            return Unauthorized(new { error = result.Error.Message });

        // Use the same cookie-based refresh token pattern as password login
        var response = result.Value;
        if (!string.IsNullOrEmpty(response.RefreshToken))
        {
            Response.Cookies.Append("refreshToken", response.RefreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddDays(7),
                Path = "/",
            });
        }

        return Ok(new
        {
            accessToken = response.AccessToken,
            expiresAt = response.ExpiresAt,
            mustChangePassword = response.MustChangePassword,
            defaultRedirectPath = response.DefaultRedirectPath,
            userProfile = response.UserProfile,
        });
    }
}

public sealed record MagicLinkRequestBody(string Email, string? TenantId = null);
public sealed record MagicLinkVerifyBody(string Token, string? TenantId = null, string? DeviceInfo = null);
