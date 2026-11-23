using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.Auth;
using global::Identity.Application.DTOs.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for regular Users (clients).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/auth/user")]
[BelongsToModule("Auth")]
public sealed partial class UserAuthController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of <see cref="UserAuthController"/>.
    /// </summary>
    public UserAuthController(ISender mediator)
    {
        _mediator = mediator;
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
        var command = new UserLoginCommand(
            request.Username,
            request.Password,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            request.StaySignedIn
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
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var command = new RegisterUserCommand(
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

        return this.ToIdempotentCreatedResult(result, "/api/v1/users/current", result.Value);
    }

    /// <summary>
    /// Refresh user access token.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var command = new RefreshTokenCommand(
            request.RefreshToken,
            Request.Headers.UserAgent.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// User logout (invalidate refresh token).
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting("token-refresh")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        var command = new RevokeRefreshTokenCommand(request.RefreshToken);
        await _mediator.Send(command);
        return NoContent();
    }
}
