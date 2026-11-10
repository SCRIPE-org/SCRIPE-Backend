using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public account setup endpoints for the token-based admin activation flow.
/// No authentication required — the setup token serves as proof of identity.
/// Pure CQRS controller — dispatches all queries and commands via AstraFlow.Mediator.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account-setup")]
[BelongsToModule("Auth")]
[EnableRateLimiting("Login")] // Strict rate limiting to prevent brute-force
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
    public async Task<IActionResult> ValidateToken([FromQuery] string token, CancellationToken ct)
    {
        var result = await _mediator.Send(new ValidateSetupTokenQuery(token), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Get custom field definitions and current values for an account being set up.
    /// Validates the token first to identify the admin and tenant.
    /// </summary>
    [HttpGet("custom-fields")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SetupCustomFieldDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCustomFields([FromQuery] string token, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSetupAccountCustomFieldsQuery(token), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Activate an admin account by setting the password, updating profile, and saving custom fields.
    /// Consumes the one-time setup token.
    /// </summary>
    [HttpPost("activate")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ActivateAccountResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ActivateAccount(
        [FromBody] ActivateAccountRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new ActivateAccountCommand(
                request.Token,
                request.Password,
                request.ConfirmPassword,
                request.FirstName,
                request.LastName,
                request.PhoneNumber,
                request.ProfileImageUrl,
                request.CustomFieldValues
            ),
            ct
        );

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        if (!result.Value.Success)
        {
            return this.BadRequestError(result.Value.ErrorMessage ?? "Account setup failed.");
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Resend the account setup email for an admin who hasn't activated yet.
    /// Generates a new token (invalidating the old one).
    /// </summary>
    [HttpPost("resend")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResendSetupEmail(
        [FromBody] ResendSetupEmailRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new ResendAccountSetupEmailCommand(request.AdminId), ct);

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
    string ConfirmPassword,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    Dictionary<string, object?>? CustomFieldValues = null
);

/// <summary>
/// Request DTO for resending setup email.
/// </summary>
public sealed record ResendSetupEmailRequest(string AdminId);
