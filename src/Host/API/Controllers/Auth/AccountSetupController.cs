
using API.Extensions;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Auth;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Public account setup endpoints for the token-based admin activation flow.
/// No authentication required — the setup token serves as proof of identity.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account-setup")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")]  // Strict rate limiting to prevent brute-force
public class AccountSetupController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILocalizer _l;

    public AccountSetupController(ISender mediator, ILocalizer localizer)
    {
        _mediator = mediator;
        _l = localizer;
    }

    /// <summary>
    /// Validate a setup token and return basic account info.
    /// Used by the setup page to display tenant name, email, etc.
    /// </summary>
    [HttpGet("validate")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SetupTokenInfo), StatusCodes.Status200OK)]
    public async Task<IActionResult> ValidateToken([FromQuery] string token)
    {
        var result = await _mediator.Send(new ValidateSetupTokenQuery(token));

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Activate an admin account by setting the password.
    /// Consumes the one-time setup token.
    /// </summary>
    [HttpPost("activate")]
    [AllowAnonymous]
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
            return this.ErrorResult(result.Error);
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
    /// Requires admins.update — the doc comment here previously claimed "only system
    /// admins" while the bare [Authorize] enforced nothing beyond "any authenticated
    /// principal" (SF-3). The handler's own admin lookup is already tenant-filtered, so
    /// admins.update plus that ambient scoping together match the claimed intent: a
    /// caller can only resend setup emails for admins that are both permission-eligible
    /// and within their own tenant.
    /// </summary>
    [HttpPost("resend")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResendSetupEmail([FromBody] ResendSetupEmailRequest request)
    {
        var result = await _mediator.Send(new ResendAccountSetupEmailCommand(request.AdminId));

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(new { success = true, message = _l["auth.setupEmailResent"] });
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
