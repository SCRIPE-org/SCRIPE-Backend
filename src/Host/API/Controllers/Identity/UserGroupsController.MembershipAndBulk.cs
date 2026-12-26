using API.Extensions;
using Core.Application.Authorization;
using global::Identity.Application.Commands.UserGroup;
using global::Identity.Application.DTOs.UserGroup;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="UserGroupsController"/> covering member management and bulk activation/deletion actions.
/// </summary>
public sealed partial class UserGroupsController
{
    // ═══════════════════════════════════════════════════════════
    // COMMANDS — MEMBER MANAGEMENT
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Add members (admins) to a user group
    /// </summary>
    [HttpPost("{groupId}/members")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddMembers(
        string groupId,
        [FromBody] AddMembersRequest request
    )
    {
        var command = new AddMembersToGroupCommand(groupId, request.UserIds);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Remove a member (operational user) from a user group
    /// </summary>
    [HttpDelete("{groupId}/members/{userId}")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(string groupId, string userId)
    {
        var command = new RemoveMemberFromGroupCommand(groupId, userId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════
    // COMMANDS — ROLE MANAGEMENT
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Set roles for a user group (nuke-and-pave: replaces all existing roles)
    /// </summary>
    [HttpPut("{groupId}/roles")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetRoles(
        string groupId,
        [FromBody] SetGroupRolesRequest request
    )
    {
        var command = new SetGroupRolesCommand(groupId, request.RoleIds)
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════
    // COMMANDS — RESTRICTION MANAGEMENT
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Set restrictions for a user group (nuke-and-pave: replaces all existing restrictions)
    /// </summary>
    [HttpPut("{groupId}/restrictions")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetRestrictions(
        string groupId,
        [FromBody] SetGroupRestrictionsRequest request
    )
    {
        var restrictions = new List<GroupRestrictionInput>();
        foreach (var r in request.Restrictions)
        {
            restrictions.Add(new GroupRestrictionInput(r.PermissionCode, r.RestrictedFields));
        }

        var command = new SetGroupRestrictionsCommand(groupId, restrictions)
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ═══════════════════════════════════════════════════════════
    // COMMANDS — BULK OPERATIONS
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Bulk activate user groups by IDs
    /// </summary>
    [HttpPost("bulk/activate")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] BulkUserGroupsActionRequest request)
    {
        var result = await _mediator.Send(
            new BulkUpdateUserGroupsStatusCommand(request.Ids, true, request.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Bulk deactivate user groups by IDs
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] BulkUserGroupsActionRequest request)
    {
        var result = await _mediator.Send(
            new BulkUpdateUserGroupsStatusCommand(request.Ids, false, request.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Bulk delete user groups by IDs
    /// </summary>
    [HttpPost("bulk/delete")]
    [PermissionRequired("user_groups.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] BulkUserGroupsActionRequest request)
    {
        var result = await _mediator.Send(
            new BulkDeleteUserGroupsCommand(request.Ids, request.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Bulk activate all user groups matching filter
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll([FromBody] BulkUserGroupsFilterRequest filter)
    {
        var result = await _mediator.Send(
            new BulkUpdateAllUserGroupsStatusCommand(filter, true, filter.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Bulk deactivate all user groups matching filter
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll(
        [FromBody] BulkUserGroupsFilterRequest filter
    )
    {
        var result = await _mediator.Send(
            new BulkUpdateAllUserGroupsStatusCommand(filter, false, filter.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Bulk delete all user groups matching filter
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [PermissionRequired("user_groups.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeleteAll([FromBody] BulkUserGroupsFilterRequest filter)
    {
        var result = await _mediator.Send(
            new BulkDeleteAllUserGroupsCommand(filter, filter.CascadeUsers)
        );
        return this.ToIdempotentOkResult(result);
    }
}
