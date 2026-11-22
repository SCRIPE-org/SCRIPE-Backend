using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.Role;
using global::Identity.Application.DTOs.Role;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="RolesController"/> covering role creation, updates, deletion, and permission assignment.
/// </summary>
public sealed partial class RolesController
{
    /// <summary>
    /// Create a new role
    /// </summary>
    [HttpPost]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request)
    {
        var command = new CreateRoleCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            request.TenantId,
            request.Priority,
            request.DefaultLandingTarget,
            request.IsLandingEnforced
        );

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            $"/api/roles/{result.Value}",
            new { id = result.Value },
            result.IsReplay()
        );
    }

    /// <summary>
    /// Create a new role for current user's tenant
    /// Uses tenant ID from JWT token
    /// </summary>
    [HttpPost("current-tenant")]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCurrentTenantRole(
        [FromBody] CreateCurrentTenantRoleRequest request
    )
    {
        var tenantId = _currentUser.TenantId;
        var encryptedTenantId = tenantId.HasValue ? _idEncryption.Encrypt(tenantId.Value) : null;

        var command = new CreateRoleCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            encryptedTenantId,
            request.Priority,
            request.DefaultLandingTarget,
            request.IsLandingEnforced
        );

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return this.ToIdempotentCreatedResult(
            $"/api/roles/{result.Value}",
            new { id = result.Value },
            result.IsReplay()
        );
    }

    /// <summary>
    /// Update a role
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("roles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateRole(string id, [FromBody] UpdateRoleRequest request)
    {
        var command = new UpdateRoleCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr,
            request.Priority,
            request.DefaultLandingTarget,
            request.IsLandingEnforced
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a role
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("roles.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteRole(string id)
    {
        var command = new DeleteRoleCommand(id);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Assign permissions to a role
    /// </summary>
    [HttpPost("{id}/permissions")]
    [PermissionRequired("roles.manage_permissions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AssignPermissions(
        string id,
        [FromBody] AssignPermissionsRequest request
    )
    {
        var command = new AssignPermissionsToRoleCommand(id, request.Permissions);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Remove a permission from a role
    /// </summary>
    [HttpDelete("{id}/permissions/{permissionId}")]
    [PermissionRequired("roles.manage_permissions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemovePermission(string id, string permissionId)
    {
        var command = new RemovePermissionFromRoleCommand(id, permissionId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Clone a role with its permissions (filtered to cloner's own permissions).
    /// Prevents privilege escalation — cloned role only gets permissions the cloner also has.
    /// </summary>
    [HttpPost("{id}/clone")]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CloneRole(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] CloneRoleRequest request
    )
    {
        var command = new CloneRoleCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr
        );

        var result = await _mediator.Send(command);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
        return this.ToIdempotentCreatedResult(
            $"/api/roles/{encryptedId}",
            new { id = encryptedId },
            result.IsReplay()
        );
    }
}
