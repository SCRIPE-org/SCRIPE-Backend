using API.Extensions;
using API.Helpers;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Admin;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Auth;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="AdminsController"/> covering role assignments, bulk lifecycle updates, and tenant transfers.
/// </summary>
public sealed partial class AdminsController
{
    /// <summary>
    /// Assign role to admin
    /// </summary>
    [HttpPost("{id}/roles")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignRole(string id, [FromBody] AssignRoleRequest request)
    {
        var command = new AssignRoleToAdminCommand(
            id,
            request.RoleId,
            request.TenantId,
            request.InheritToChildren,
            request.ExpiresAt
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Remove role from admin
    /// </summary>
    [HttpDelete("{id}/roles/{roleId}")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveRole(
        string id,
        string roleId,
        [FromQuery] string? tenantId = null
    )
    {
        var command = new RemoveRoleFromAdminCommand(id, roleId, tenantId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Sync all roles for an admin (Nuke &amp; Pave pattern).
    /// Replaces ALL existing roles with the provided list.
    /// </summary>
    [HttpPost("{id}/roles/sync")]
    [PermissionRequired("admins.assign_roles")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SyncRoles(string id, [FromBody] SyncRolesRequest request)
    {
        var assignments = new List<RoleAssignmentDto>();
        foreach (var a in request.Assignments)
        {
            assignments.Add(new RoleAssignmentDto(a.RoleId, a.TenantId, a.InheritToChildren));
        }

        var result = await _mediator.Send(
            new SyncAdminRolesCommand(id, assignments, request.ScopeTenantId)
        );

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Activate selected admins
    /// </summary>
    [HttpPost("bulk/activate")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] BulkIdsRequest ids)
    {
        if (!TryDecryptIds(ids, out var decryptedIds))
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "Invalid admin identifier.")
            );
        var command = new BulkUpdateAdminsStatusCommand(decryptedIds, true);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate selected admins
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] BulkIdsRequest ids)
    {
        if (!TryDecryptIds(ids, out var decryptedIds))
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "Invalid admin identifier.")
            );
        var command = new BulkUpdateAdminsStatusCommand(decryptedIds, false);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete selected admins (Soft Delete)
    /// </summary>
    [HttpPost("bulk/delete")]
    [PermissionRequired("admins.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] BulkIdsRequest ids)
    {
        if (!TryDecryptIds(ids, out var decryptedIds))
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "Invalid admin identifier.")
            );
        var command = new BulkDeleteAdminsCommand(Ids: decryptedIds);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    private bool TryDecryptIds(IEnumerable<string> ids, out List<Guid> decrypted)
    {
        decrypted = [];
        var seen = new HashSet<Guid>();
        foreach (var rawId in ids)
        {
            if (string.IsNullOrWhiteSpace(rawId))
            {
                decrypted = [];
                return false;
            }

            var resolved = _idEncryption.TryDecrypt(rawId);
            if (!resolved.HasValue || resolved.Value == Guid.Empty)
            {
                decrypted = [];
                return false;
            }

            if (seen.Add(resolved.Value))
            {
                decrypted.Add(resolved.Value);
            }
        }

        return true;
    }

    /// <summary>
    /// Activate ALL matching admins
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll([FromBody] BulkAdminsFilterRequest filter)
    {
        var command = new BulkUpdateAdminsStatusCommand(null, true, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate ALL matching admins
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll([FromBody] BulkAdminsFilterRequest filter)
    {
        var command = new BulkUpdateAdminsStatusCommand(
            null,
            false,
            filter.Search,
            filter.IsActive
        );
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete ALL matching admins
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [PermissionRequired("admins.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeleteAll([FromBody] BulkAdminsFilterRequest request)
    {
        var command = new BulkDeleteAdminsCommand(
            request.TenantId,
            request.Search,
            request.IsActive
        );
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Impersonate an admin.
    /// DEPRECATED: Use POST /api/v1/auth/admin/impersonate/{id} instead.
    /// That endpoint is under the auth prefix where CookieAuthMiddleware sets httpOnly cookies.
    /// </summary>
    [HttpPost("{id}/impersonate")]
    [PermissionRequired("admins.impersonate")]
    [Obsolete("Use AdminAuthController.Impersonate which supports cookie-based auth")]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Impersonate(
        string id,
        [FromHeader(Name = "X-Sudo-Token")] string? sudoToken = null
    )
    {
        var command = new ImpersonateAdminCommand(id, sudoToken);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Transfer admin to another tenant
    /// </summary>
    [HttpPost("{id}/transfer")]
    [PermissionRequired("admins.transfer")]
    public async Task<IActionResult> Transfer(string id, [FromBody] TransferAdminRequest request)
    {
        var command = new TransferAdminCommand(id, request.TargetTenantId, request.TargetRoleId);
        var result = await _mediator.Send(command);

        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Transfer protection flag from the currently protected admin to another admin within the same tenant
    /// </summary>
    [HttpPost("transfer-protection")]
    [PermissionRequired("admins.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TransferProtection(
        [FromBody] TransferProtectionRequest request
    )
    {
        var command = new TransferProtectionCommand(request.TargetAdminId);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }
}
