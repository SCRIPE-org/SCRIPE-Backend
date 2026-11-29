using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.Role;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.Queries.Role;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Role-level per-workspace start-page policy endpoints for <see cref="RolesController"/>.
/// </summary>
public sealed partial class RolesController
{
    /// <summary>
    /// Gets the sparse per-workspace start-page policies configured on a single role.
    /// </summary>
    [HttpGet("{id}/workspace-entries")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<RoleWorkspaceEntryPolicyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoleWorkspaceEntries(string id, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetRoleWorkspaceEntriesQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Atomically replaces the sparse per-workspace start-page policies configured on a mutable role.
    /// Passing an empty <c>policies</c> array clears all workspace entry overrides on the role.
    /// </summary>
    [HttpPut("{id}/workspace-entries")]
    [PermissionRequired("roles.update")]
    [ProducesResponseType(typeof(List<RoleWorkspaceEntryPolicyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpsertRoleWorkspaceEntries(
        string id,
        [FromBody] UpsertRoleWorkspaceEntriesRequest request,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new UpsertRoleWorkspaceEntriesCommand(id, request.Policies, request.RowVersion),
            ct
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Idempotently deletes a single workspace start-page policy from a mutable role.
    /// </summary>
    [HttpDelete("{id}/workspace-entries/{workspaceKey}")]
    [PermissionRequired("roles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteRoleWorkspaceEntry(
        string id,
        string workspaceKey,
        CancellationToken ct
    )
    {
        var result = await _mediator.Send(
            new DeleteRoleWorkspaceEntryCommand(id, workspaceKey),
            ct
        );
        if (result.IsFailure)
            return this.ErrorResult(result.Error);

        if (result.IsReplay())
            this.MarkIdempotentReplay();

        return NoContent();
    }
}
