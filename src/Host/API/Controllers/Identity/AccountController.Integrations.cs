using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Connected SSO providers and Personal Access Token integration endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Lists connected SSO identity providers and active Personal Access Tokens.
    /// </summary>
    [HttpGet("integrations")]
    [ProducesResponseType(typeof(AccountIntegrationsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetIntegrations(CancellationToken ct) =>
        SendResult(new GetAccountIntegrationsQuery(), ct);

    /// <summary>
    /// Creates a new Personal Access Token or external integration link.
    /// </summary>
    [HttpPost("integrations")]
    [ProducesResponseType(typeof(CreatedAccountIntegrationItemResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> CreateIntegrationItem(
        [FromBody] CreateAccountIntegrationItemRequest request,
        CancellationToken ct
    ) => SendIdempotentResult(new CreateAccountIntegrationItemCommand(request), ct);

    /// <summary>
    /// Updates metadata, least-privilege scopes, CIDR restrictions, or expiration of an active Personal Access Token.
    /// </summary>
    [HttpPut("integrations/pats/{patId}")]
    [ProducesResponseType(typeof(AccountPersonalAccessTokenDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdatePersonalAccessToken(
        string patId,
        [FromBody] UpdatePersonalAccessTokenRequest request,
        CancellationToken ct
    ) => SendIdempotentResult(new UpdatePersonalAccessTokenCommand(patId, request), ct);

    /// <summary>
    /// Rotates the secret hash of an active Personal Access Token while preserving metadata and CIDR rules.
    /// </summary>
    [HttpPost("integrations/pats/{patId}/roll")]
    [ProducesResponseType(typeof(CreatedAccountIntegrationItemResultDto), StatusCodes.Status200OK)]
    public Task<IActionResult> RollPersonalAccessToken(string patId, CancellationToken ct) =>
        SendIdempotentResult(new RollPersonalAccessTokenCommand(patId), ct);

    /// <summary>
    /// Lists active permanent OAuth/OIDC application authorizations granted by the signed-in operator.
    /// </summary>
    [HttpGet("integrations/app-grants")]
    [ProducesResponseType(
        typeof(IReadOnlyList<AccountAppAuthorizationDto>),
        StatusCodes.Status200OK
    )]
    public Task<IActionResult> GetAppGrants(CancellationToken ct)
    {
        if (IsDisallowedAppGrantAuthMethod(out var forbidden))
            return Task.FromResult(forbidden);

        return SendResult(new GetAccountAppAuthorizationsQuery(), ct);
    }

    /// <summary>
    /// Withdraws a single permanent OAuth/OIDC application authorization owned by the signed-in operator,
    /// revoking all linked access and refresh tokens.
    /// </summary>
    [HttpDelete("integrations/app-grants/{authorizationId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WithdrawAppGrant(
        string authorizationId,
        CancellationToken ct
    )
    {
        if (IsDisallowedAppGrantAuthMethod(out var forbidden))
            return forbidden;

        var result = await _sender.Send(
            new WithdrawAccountAppAuthorizationCommand(authorizationId),
            ct
        );
        return this.ToIdempotentOkResult(result, new { message = "App authorization withdrawn." });
    }

    private bool IsDisallowedAppGrantAuthMethod(out IActionResult forbidden)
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

    /// <summary>
    /// Revokes or deletes an integration item owned by the current operator.
    /// </summary>
    [HttpDelete("integrations/{itemType}/{itemId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteIntegrationItem(
        string itemType,
        string itemId,
        CancellationToken ct
    )
    {
        var result = await _sender.Send(
            new DeleteAccountIntegrationItemCommand(itemType, itemId),
            ct
        );
        return this.ToIdempotentOkResult(result, new { message = $"{itemType} item revoked." });
    }
}
