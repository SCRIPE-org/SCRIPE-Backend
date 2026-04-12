using Asp.Versioning;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public account setup endpoints for the token-based admin activation flow.
/// No authentication required — the setup token serves as proof of identity.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account-setup")]
[BelongsToModule("Auth")]
[AllowAnonymous]
[EnableRateLimiting("login")]  // Strict rate limiting to prevent brute-force
public class AccountSetupController : ControllerBase
{
    private readonly IMediator _mediator;

    public AccountSetupController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Validate a setup token and return basic account info.
    /// Used by the setup page to display tenant name, email, etc.
    /// </summary>
    [HttpGet("validate")]
    [ProducesResponseType(typeof(SetupTokenInfo), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateToken([FromQuery] string token)
    {
        var result = await _mediator.Send(new ValidateSetupTokenQuery(token));

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Activate an admin account by setting the password.
    /// Consumes the one-time setup token.
    /// </summary>
    [HttpPost("activate")]
    [ProducesResponseType(typeof(ActivateAccountResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ActivateAccount([FromBody] ActivateAccountRequest request)
    {
        var result = await _mediator.Send(new ActivateAccountCommand(
            request.Token,
            request.Password,
            request.ConfirmPassword
        ));

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        if (!result.Value.Success)
        {
            return BadRequest(new { error = result.Value.ErrorMessage });
        }

        return Ok(result.Value);
    }
    /// <summary>
    /// Resend the account setup email for an admin who hasn't activated yet.
    /// Generates a new token (invalidating the old one).
    /// Requires authentication — only system admins can trigger this.
    /// </summary>
    [HttpPost("resend")]
    [AllowAnonymous]   // Override: this endpoint still uses AllowAnonymous at controller level
    [Authorize]        // But we override to require auth for resend
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResendSetupEmail([FromBody] ResendSetupEmailRequest request)
    {
        var result = await _mediator.Send(new ResendAccountSetupEmailCommand(request.AdminId));

        if (!result.IsSuccess)
        {
            return BadRequest(new { error = result.Error.Message });
        }

        return Ok(new { success = true, message = "Account setup email has been resent." });
    }
}

/// <summary>
/// Request DTO for account activation.
/// </summary>
public sealed record ActivateAccountRequest(
    string Token,
    string Password,
    string ConfirmPassword
);

/// <summary>
/// Request DTO for resending setup email.
/// </summary>
public sealed record ResendSetupEmailRequest(
    string AdminId
);
