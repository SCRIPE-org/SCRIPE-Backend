using System.Security.Claims;
using API.Extensions;
using API.Security;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.Options;
using global::Identity.Application.Queries.Admin;
using global::Identity.Application.Queries.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for Admin users.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/admin")]
[BelongsToModule("Auth")]
public sealed partial class AdminAuthController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IOptions<BrandingSettings>? _brandingOptions;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminAuthController"/>.
    /// </summary>
    public AdminAuthController(
        ISender mediator,
        IOptions<BrandingSettings>? brandingOptions = null,
        IOptions<CentralFederationOptions>? federationOptions = null
    )
    {
        _mediator = mediator;
        _brandingOptions = brandingOptions;
        _federationOptions = federationOptions;
    }

    /// <summary>
    /// Admin login.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] AdminLoginRequest request)
    {
        var command = new AdminLoginCommand(
            request.Identifier,
            request.Password,
            request.TenantId,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            request.IsPlatformAdmin,
            request.StaySignedIn,
            request.BreakGlass,
            Request.Headers.Origin.FirstOrDefault()
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Refresh admin access token.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        if (
            await RefreshTokenRateLimitHelper.TryEnforceBodyRefreshBurstLimitAsync(
                HttpContext,
                request.RefreshToken
            ) is
            { } rateLimited
        )
        {
            return rateLimited;
        }

        var command = new RefreshTokenCommand(
            request.RefreshToken,
            Request.Headers.UserAgent.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.Origin.FirstOrDefault(),
            ExpectedPrincipalType: "admin"
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Discover all tenants/workspaces associated with an email address.
    /// Public endpoint — used to power the workspace picker on the login page.
    /// Returns only display info (tenant name, code) — never passwords or tokens.
    /// </summary>
    [HttpPost("discover-workspaces")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(DiscoverWorkspacesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DiscoverWorkspaces(
        [FromBody] DiscoverWorkspacesRequest request
    )
    {
        var query = new DiscoverWorkspacesQuery(request.Email);
        var result = await _mediator.Send(query);
        // Always return 200 — never reveal whether the email exists
        return Ok(result.IsSuccess ? result.Value : new DiscoverWorkspacesResponse([], false));
    }

    /// <summary>
    /// Admin logout (invalidate refresh token and evict session cookies honoring <c>LogoutScope</c>).
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request = null)
    {
        var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        var oidcCookieName = _brandingOptions?.Value?.OidcSessionCookie ?? "scr.oidc.session";
        var refreshToken = !string.IsNullOrWhiteSpace(request?.RefreshToken)
            ? request.RefreshToken
            : Request?.Headers["X-Refresh-Token"].FirstOrDefault()
                ?? Request?.Cookies[cookieName]
                ?? Request?.Cookies["scr_refresh_token"];

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            await _mediator.Send(new RevokeRefreshTokenCommand(refreshToken));
        }

        if (HttpContext is not null && Response is not null)
        {
            var clearOidcSession = AuthLogoutScopeHelper.ShouldClearOidcSession(
                request?.LogoutScope,
                _federationOptions
            );
            HttpContext.Items[AuthLogoutScopeHelper.ClearOidcSessionItemKey] = clearOidcSession;

            var hostEnv =
                HttpContext.RequestServices?.GetService(
                    typeof(Microsoft.Extensions.Hosting.IHostEnvironment)
                ) as Microsoft.Extensions.Hosting.IHostEnvironment;
            var isDev = string.Equals(
                hostEnv?.EnvironmentName,
                Microsoft.Extensions.Hosting.Environments.Development,
                StringComparison.OrdinalIgnoreCase
            );
            Core.Infrastructure.Security.AuthCookiePolicy.ClearSessionCookies(
                Response,
                HttpContext,
                isDev,
                cookieName,
                oidcCookieName,
                clearOidcSession: clearOidcSession
            );
        }

        return NoContent();
    }

    /// <summary>
    /// Get current authenticated principal profile and active permissions.
    /// </summary>
    [HttpGet("principal")]
    [AdminOnly]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentPrincipal(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetCurrentPrincipalQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    #region Session Management

    /// <summary>
    /// List all active sessions for current admin.
    /// </summary>
    [HttpGet("sessions")]
    [AdminOnly]
    [EnableRateLimiting("read-api")]
    [ProducesResponseType(typeof(IReadOnlyList<ActiveSessionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSessions(
        [FromHeader(Name = "X-Refresh-Token")] string? currentToken = null
    )
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var cookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        currentToken ??= Request.Cookies[cookieName];
        currentToken ??= Request.Cookies["scr_refresh_token"];

        var query = new GetCurrentPrincipalSessionsQuery(id, currentToken);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revoke a specific session.
    /// </summary>
    [HttpDelete("sessions/{tokenId}")]
    [AdminOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RevokeSession(string tokenId)
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RevokeSessionCommand(id, tokenId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Revoke all sessions except the current one.
    /// </summary>
    [HttpPost("sessions/revoke-all")]
    [AdminOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAllSessions([FromBody] RefreshTokenRequest request)
    {
        var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new RevokeAllSessionsCommand(id, request.RefreshToken);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return this.ToIdempotentOkResult(result, new { revokedCount = result.Value });
    }

    #endregion
}
