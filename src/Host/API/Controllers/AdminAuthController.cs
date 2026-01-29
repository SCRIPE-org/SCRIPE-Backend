using Core.Application.Authorization;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Admin;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Authentication endpoints for Admin users
/// </summary>
[ApiController]
[Route("api/auth/admin")]
public class AdminAuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminAuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Admin login
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] AdminLoginRequest request)
    {
        var command = new AdminLoginCommand(
            request.Username,
            request.Password,
            request.DeviceInfo,
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// Refresh admin access token
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        var command = new RefreshTokenCommand(
            request.RefreshToken,
            Request.Headers.UserAgent.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString()
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get current admin's profile
    /// </summary>
    [HttpGet("me")]
    [AdminOnly]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMe()
    {
        var query = new GetCurrentAdminQuery();
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Unauthorized => Unauthorized(
                    new { error = result.Error.Message }
                ),
                _ => NotFound(new { error = result.Error.Message }),
            };
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Admin logout (invalidate refresh token)
    /// </summary>
    [HttpPost("logout")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request)
    {
        var command = new RevokeRefreshTokenCommand(request.RefreshToken);
        await _mediator.Send(command);
        return NoContent();
    }

    #region Two-Factor Authentication (2FA)

    /// <summary>
    /// Enable 2FA - Returns QR code and backup codes
    /// </summary>
    [HttpPost("2fa/enable")]
    [AdminOnly]
    [ProducesResponseType(typeof(Enable2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Enable2FA()
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Enable2FACommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Confirm 2FA setup by verifying code from authenticator app
    /// </summary>
    [HttpPost("2fa/confirm")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Confirm2FA([FromBody] Confirm2FARequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Confirm2FACommand(id, request.Code);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA enabled successfully" })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Verify 2FA code during login
    /// </summary>
    [HttpPost("2fa/verify")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(Verify2FAResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Verify2FA([FromBody] Verify2FARequest request)
    {
        var command = new Verify2FACommand(
            request.Username,
            request.Password,
            request.Code
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(result.Value)
            : Unauthorized(new { error = result.Error.Message });
    }

    /// <summary>
    /// Disable 2FA for account
    /// </summary>
    [HttpPost("2fa/disable")]
    [AdminOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Disable2FA([FromBody] Disable2FARequest request)
    {
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(adminId) || !Guid.TryParse(adminId, out var id))
            return Unauthorized();

        var command = new Disable2FACommand(id, request.Password);
        var result = await _mediator.Send(command);

        return result.IsSuccess
            ? Ok(new { message = "2FA disabled successfully" })
            : BadRequest(new { error = result.Error.Message });
    }

    #endregion
}
