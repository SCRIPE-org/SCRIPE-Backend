using API.Extensions;
using API.Security;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.CustomerAccount;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.CustomerAccount;
using global::Identity.Application.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for regular Users (clients).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/customer-account")]
[BelongsToModule("Auth")]
public sealed partial class CustomerAccountAuthController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IOptions<BrandingSettings>? _brandingOptions;
    private readonly IOptions<CentralFederationOptions>? _federationOptions;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountAuthController"/>.
    /// </summary>
    public CustomerAccountAuthController(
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
    /// User login.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var command = new CustomerAccountLoginCommand(
            request.Username,
            request.Password,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            request.StaySignedIn,
            Request.Headers.Origin.FirstOrDefault()
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// External provider login (Google, Facebook, Apple, Microsoft).
    /// </summary>
    [HttpPost("login/{provider}")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExternalLogin(
        string provider,
        [FromBody] ExternalLoginRequest request
    )
    {
        var command = new ExternalLoginCommand(
            provider,
            request.Token,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// User registration — accepts the tenant's public code (not encrypted ID).
    /// The handler resolves the code to a tenant internally.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("Login")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var command = new RegisterCustomerAccountCommand(
            request.Username,
            request.Password,
            request.Email,
            request.PhoneNumber,
            request.TenantCode
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            result,
            "/api/v1/customer-accounts/current",
            result.Value
        );
    }

    /// <summary>
    /// Refresh user access token.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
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
            ExpectedPrincipalType: "customer_account"
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// User logout (invalidate refresh token and evict session cookies honoring <c>LogoutScope</c>).
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request = null)
    {
        var refreshToken = ResolveRefreshToken(request?.RefreshToken);

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            await _mediator.Send(new RevokeRefreshTokenCommand(refreshToken));
        }

        if (HttpContext is not null && Response is not null)
        {
            var requestedLogoutScope = request?.LogoutScope
                ?? Request?.Query["logoutScope"].FirstOrDefault();
            var clearOidcSession = AuthLogoutScopeHelper.ShouldClearOidcSession(
                requestedLogoutScope,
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
            var refreshCookieName = _brandingOptions?.Value?.RefreshTokenCookie
                ?? "scr_refresh_token";
            var oidcCookieName = _brandingOptions?.Value?.OidcSessionCookie ?? "scr.oidc.session";
            Core.Infrastructure.Security.AuthCookiePolicy.ClearSessionCookies(
                Response,
                HttpContext,
                isDev,
                refreshCookieName,
                oidcCookieName,
                clearOidcSession: clearOidcSession
            );
        }

        return NoContent();
    }

    /// <summary>
    /// Change authenticated end-user password and rotate active session tokens in-place.
    /// </summary>
    [HttpPost("change-password")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] CustomerAccountChangePasswordRequest request,
        CancellationToken ct = default
    )
    {
        var refreshToken = ResolveRefreshToken(request.RefreshToken);

        var result = await _mediator.Send(
            new ChangeCustomerAccountPasswordCommand(
                request.CurrentPassword,
                request.NewPassword,
                request.ConfirmPassword,
                request.TwoFactorCode,
                refreshToken,
                Request?.Headers.UserAgent.ToString(),
                HttpContext?.Connection.RemoteIpAddress?.ToString()
            ),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Completes mandatory first-login or expired password change for an authenticated end-user
    /// (<c>mcp=true</c>), rotating session tokens in-place.
    /// </summary>
    [HttpPost("force-change-password")]
    [Core.Application.Authorization.CustomerAccountOnly]
    [EnableRateLimiting("per-user")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ForceChangePassword(
        [FromBody] ForceChangePasswordRequest request,
        CancellationToken ct = default
    )
    {
        var refreshToken = ResolveRefreshToken(request.RefreshToken);

        var result = await _mediator.Send(
            new ForceCustomerAccountChangePasswordCommand(
                request.NewPassword,
                request.ConfirmPassword,
                refreshToken,
                Request?.Headers.UserAgent.ToString(),
                HttpContext?.Connection.RemoteIpAddress?.ToString()
            ),
            ct
        );

        return this.ToIdempotentOkResult(result);
    }

    private string? ResolveRefreshToken(string? bodyToken)
    {
        if (!string.IsNullOrWhiteSpace(bodyToken))
            return bodyToken;

        var refreshCookieName = _brandingOptions?.Value?.RefreshTokenCookie ?? "scr_refresh_token";
        return Request?.Headers["X-Refresh-Token"].FirstOrDefault()
            ?? Request?.Cookies[refreshCookieName]
            ?? Request?.Cookies["scr_refresh_token"];
    }
}
