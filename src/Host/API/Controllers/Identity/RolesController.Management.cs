using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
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
            request.IsLandingEnforced,
            request.PermissionIds,
            request.Permissions
        )
        {
            StepUpToken = HttpContext?.Request?.Headers["X-Sudo-Token"].FirstOrDefault(),
        };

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
            request.IsLandingEnforced,
            request.PermissionIds,
            request.Permissions
        )
        {
            StepUpToken = HttpContext?.Request?.Headers["X-Sudo-Token"].FirstOrDefault(),
        };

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
    /// Delete a role, optionally transferring assigned administrators to a fallback role.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("roles.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DeleteRole(
        string id,
        [FromQuery] string? fallbackRoleId = null
    )
    {
        var command = new DeleteRoleCommand(id, fallbackRoleId);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Bulk soft-delete selected roles (fail-closed if any role ID is invalid, system-protected, or assigned to admins).
    /// </summary>
    [HttpPost("bulk/delete")]
    [PermissionRequired("roles.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> BulkDeleteRoles([FromBody] BulkIdsRequest? ids)
    {
        if (ids is null || ids.Count == 0)
        {
            return this.ErrorResult(
                Error.Validation(
                    ErrorCodes.InvalidId,
                    "At least one role ID is required for bulk deletion."
                )
            );
        }

        var decryptedIds = new List<Guid>(ids.Count);
        foreach (var rawId in ids)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                return this.ErrorResult(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        "Invalid role ID in bulk delete request."
                    )
                );
            }

            var decrypted = _idEncryption.TryDecrypt(rawId.Trim());
            if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
            {
                return this.ErrorResult(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        "Invalid role ID in bulk delete request."
                    )
                );
            }

            decryptedIds.Add(decrypted.Value);
        }

        var command = new BulkDeleteRolesCommand(decryptedIds.Distinct().ToList());
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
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
        var command = new AssignPermissionsToRoleCommand(id, request.Permissions)
        {
            StepUpToken = HttpContext?.Request?.Headers["X-Sudo-Token"].FirstOrDefault(),
        };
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
        var command = new RemovePermissionFromRoleCommand(id, permissionId)
        {
            StepUpToken = HttpContext?.Request?.Headers["X-Sudo-Token"].FirstOrDefault(),
        };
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
