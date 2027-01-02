using API.Extensions;
using API.Helpers;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

public sealed partial class CustomerAccountsController
{
    /// <summary>
    /// Lists active permanent OAuth/OIDC application authorizations granted by the signed-in customer account.
    /// </summary>
    [HttpGet("current/app-grants")]
    [CustomerAccountOnly]
    [ProducesResponseType(
        typeof(IReadOnlyList<AccountAppAuthorizationDto>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCurrentAppGrants(CancellationToken ct)
    {
        if (IsDisallowedCustomerAppGrantAuthMethod(out var forbidden))
            return forbidden;

        var result = await _mediator.Send(new GetAccountAppAuthorizationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Withdraws a single permanent OAuth/OIDC application authorization owned by the signed-in customer account,
    /// revoking all linked access and refresh tokens.
    /// </summary>
    [HttpDelete("current/app-grants/{authorizationId}")]
    [CustomerAccountOnly]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WithdrawCurrentAppGrant(
        string authorizationId,
        CancellationToken ct
    )
    {
        if (IsDisallowedCustomerAppGrantAuthMethod(out var forbidden))
            return forbidden;

        var result = await _mediator.Send(
            new WithdrawAccountAppAuthorizationCommand(authorizationId),
            ct
        );
        return this.ToIdempotentOkResult(result, new { message = "App authorization withdrawn." });
    }

    private bool IsDisallowedCustomerAppGrantAuthMethod(out IActionResult forbidden)
    {
        var user = HttpContext?.User;
        var authMethod = user?.FindFirst("auth_method")?.Value;
        if (
            string.Equals(authMethod, "pat", StringComparison.OrdinalIgnoreCase)
            || string.Equals(authMethod, "api_key", StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                authMethod,
                OidcGrantConstants.DelegatedAuthMethod,
                StringComparison.OrdinalIgnoreCase
            )
            || !string.IsNullOrWhiteSpace(user?.FindFirst("oi_au_id")?.Value)
        )
        {
            forbidden = this.ErrorResult(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Personal Access Tokens, API keys, and delegated OAuth tokens cannot manage app authorizations."
                )
            );
            return true;
        }

        forbidden = null!;
        return false;
    }
}
