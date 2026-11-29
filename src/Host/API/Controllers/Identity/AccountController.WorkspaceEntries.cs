using API.Extensions;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.DTOs.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Per-workspace personal start-page endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Saves or updates the authenticated administrator's personal start-page override
    /// for a single workspace within the current operating context.
    /// </summary>
    [HttpPut("preferences/workspace-entries/{workspaceKey}")]
    [ProducesResponseType(typeof(AdminWorkspaceEntryPreferenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public Task<IActionResult> SetWorkspaceEntryPreference(
        string workspaceKey,
        [FromBody] SetAdminWorkspaceEntryRequest request,
        CancellationToken ct
    ) =>
        SendIdempotentResult(
            new SetAdminWorkspaceEntryCommand(workspaceKey, request)
            {
                RowVersion = request.RowVersion,
            },
            ct
        );

    /// <summary>
    /// Clears the authenticated administrator's personal start-page override for a single
    /// workspace within the current operating context.
    /// </summary>
    [HttpDelete("preferences/workspace-entries/{workspaceKey}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ResetWorkspaceEntryPreference(
        string workspaceKey,
        CancellationToken ct
    )
    {
        if (IsPatAuthentication())
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    error = "Personal Access Tokens are not permitted on Account Console endpoints.",
                }
            );

        var result = await _sender.Send(new ResetAdminWorkspaceEntryCommand(workspaceKey), ct);
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }
}
