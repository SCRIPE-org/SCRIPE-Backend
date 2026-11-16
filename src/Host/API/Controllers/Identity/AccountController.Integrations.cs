using API.Extensions;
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
    public Task<IActionResult> RollPersonalAccessToken(
        string patId,
        CancellationToken ct
    ) => SendIdempotentResult(new RollPersonalAccessTokenCommand(patId), ct);

    /// <summary>
    /// Revokes or deletes an integration item owned by the current administrator.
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
