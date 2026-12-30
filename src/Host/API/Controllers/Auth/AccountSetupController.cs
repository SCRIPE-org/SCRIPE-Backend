using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Application.Commands.Auth;
using Identity.Application.Queries.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public account setup endpoints for the token-based user activation flow.
/// No authentication required — the setup token serves as proof of identity.
/// Pure CQRS controller — dispatches all queries and commands via AstraFlow.Mediator.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/account-setup")]
[BelongsToModule("Auth")]
[EnableRateLimiting("account-setup")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountSetupController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="AccountSetupController"/>.
    /// </summary>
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
    public async Task<IActionResult> ValidateToken(
        [FromQuery] string? token = null,
        [FromHeader(Name = "X-Setup-Token")] string? headerToken = null,
        CancellationToken ct = default
    )
    {
        var effectiveToken = !string.IsNullOrWhiteSpace(headerToken)
            ? headerToken
            : (token ?? string.Empty);
        var result = await _mediator.Send(new ValidateSetupTokenQuery(effectiveToken), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Get custom field definitions and current values for an account being set up.
    /// Validates the token first to identify the user and tenant.
    /// </summary>
    [HttpGet("custom-fields")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SetupCustomFieldDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCustomFields(
        [FromQuery] string? token = null,
        [FromHeader(Name = "X-Setup-Token")] string? headerToken = null,
        CancellationToken ct = default
    )
    {
        var effectiveToken = !string.IsNullOrWhiteSpace(headerToken)
            ? headerToken
            : (token ?? string.Empty);
        var result = await _mediator.Send(new GetSetupAccountCustomFieldsQuery(effectiveToken), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Activate a user account by setting the password, updating profile, and saving custom fields.
    /// Consumes the one-time setup token.
    /// </summary>
    [HttpPost("activate")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ActivateAccountResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ActivateAccount(
        [FromBody] ActivateAccountRequest request,
        [FromHeader(Name = "X-Setup-Token")] string? headerToken = null,
        CancellationToken ct = default
    )
    {
        var effectiveToken = !string.IsNullOrWhiteSpace(request.Token)
            ? request.Token
            : (headerToken ?? string.Empty);
        var result = await _mediator.Send(
            new ActivateAccountCommand(
                effectiveToken,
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

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Resend the account setup email for a user who hasn't activated yet.
    /// Generates a new token (invalidating the old one).
    /// </summary>
    [HttpPost("resend")]
    [Authorize]
    [OperationalUserOnly]
    [PermissionRequired("users.update")]
    [EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ResendSetupEmail(
        [FromBody] ResendSetupEmailRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(new ResendAccountSetupEmailCommand(request.UserId), ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentOkResult(
            result,
            new { success = true, message = _l["auth.setupEmailResent"] }
        );
    }
}
