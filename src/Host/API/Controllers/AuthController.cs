using Identity.Application.Commands.Auth;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;

    public AuthController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Admin login
    /// </summary>
    [HttpPost("admin/login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AdminLogin([FromBody] AdminLoginRequest request)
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
    /// User (client) login
    /// </summary>
    [HttpPost("user/login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UserLogin([FromBody] LoginRequest request)
    {
        var command = new UserLoginCommand(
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
    /// User (client) registration
    /// </summary>
    [HttpPost("user/register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var command = new RegisterUserCommand(
            request.Username,
            request.Password,
            request.Email,
            request.PhoneNumber
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created("/api/auth/me", result.Value);
    }

    /// <summary>
    /// Refresh access token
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
    /// Get current user info
    /// </summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(CurrentUserResponse), StatusCodes.Status200OK)]
    public IActionResult GetCurrentUser()
    {
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var username = User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
        var isAdmin = User.FindFirst("admin")?.Value == "true";
        var tenantId = User.FindFirst("tenantId")?.Value;

        var roles = User.FindAll(System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value)
            .ToList();

        var permissions = User.FindAll("permission").Select(c => c.Value).ToList();

        return Ok(
            new CurrentUserResponse(
                Id: userId ?? "",
                Username: username ?? "",
                FirstName: null,
                LastName: null,
                Email: null,
                IsAdmin: isAdmin,
                TenantId: tenantId,
                TenantName: null,
                Roles: roles,
                Permissions: permissions
            )
        );
    }
}
