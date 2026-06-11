
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.Commands.Role;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.Queries.Role;
using global::Identity.Domain.Interfaces;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Role management endpoints for CRUD, permission assignment, cloning, and tenant-scoped roles.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class RolesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IRoleRepository _roleRepository;

    public RolesController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IRoleRepository roleRepository
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _roleRepository = roleRepository;
    }

    /// <summary>
    /// Get paginated list of roles
    /// </summary>
    [HttpGet]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(PagedResult<RoleResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRoles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? tenantId = null,
        [FromQuery] bool strict = false
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetRolesQuery(page, pageSize, search, tenantId, strict);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // NOTE: byTenantId/{tenantId} endpoint removed - use GET /api/Tenants/{id}/roles instead

    /// <summary>
    /// Get roles belonging to the current user's tenant
    /// - Super admin (TenantId = null): returns system roles (TenantId = null)
    /// - Tenant user: returns only their tenant's roles
    /// </summary>
    [HttpGet("myTenantRoles")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(PagedResult<RoleListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMyTenantRoles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetMyTenantRolesQuery(page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get available permissions for role assignment in current user's tenant
    /// - Super admin: returns ALL permissions
    /// - Tenant user: returns only their tenant's permission pool
    /// </summary>
    [HttpGet("myTenant/available-permissions")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantAvailablePermissions(
        [FromQuery] string? category = null
    )
    {
        var query = new GetMyTenantAvailablePermissionsQuery(category);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get available permissions for role assignment grouped by Module → Category.
    /// - Super admin: full catalog grouped
    /// - Tenant user: tenant's permission pool grouped
    /// Backend-driven hierarchy — no client-side grouping needed.
    /// Used by the Role Detail page permission tree.
    /// </summary>
    [HttpGet("myTenant/available-permissions/grouped")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<PermissionModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantAvailablePermissionsGrouped(
        [FromQuery] string? search = null
    )
    {
        var query = new GetMyTenantAvailablePermissionsGroupedQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get role by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(RoleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRole(string id)
    {
        var query = new GetRoleByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get count of admins assigned to this role
    /// Used for delete warning dialog
    /// </summary>
    [HttpGet("{id}/admin-count")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAdminCount(string id)
    {
        var decryptedId = _idEncryption.Decrypt(id);
        if (decryptedId == Guid.Empty)
        {
            return NotFound(new { error = "Invalid role ID" });
        }

        var count = await _roleRepository.CountAdminsWithRoleAsync(
            decryptedId,
            HttpContext.RequestAborted
        );
        return Ok(count);
    }

    /// <summary>
    /// Get role's permissions
    /// </summary>
    [HttpGet("{id}/permissions")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<RolePermissionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRolePermissions(string id)
    {
        var query = new GetRolePermissionsQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new role
    /// </summary>
    [HttpPost]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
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
            request.Priority
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/roles/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Create a new role for current user's tenant
    /// Uses tenant ID from JWT token
    /// </summary>
    [HttpPost("createForMyTenant")]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateRoleForMyTenant(
        [FromBody] CreateRoleForMyTenantRequest request
    )
    {
        // Get tenant ID from current user's token
        var tenantId = _currentUser.TenantId;
        var encryptedTenantId = tenantId.HasValue ? _idEncryption.Encrypt(tenantId.Value) : null;

        var command = new CreateRoleCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            encryptedTenantId,
            request.Priority
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/roles/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Update a role
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("roles.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateRole(string id, [FromBody] UpdateRoleRequest request)
    {
        var command = new UpdateRoleCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr,
            request.Priority
        );
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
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
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> DeleteRole(string id)
    {
        var command = new DeleteRoleCommand(id);
        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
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

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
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

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Clone a role with its permissions (filtered to cloner's own permissions).
    /// Prevents privilege escalation — cloned role only gets permissions the cloner also has.
    /// </summary>
    [HttpPost("{id}/clone")]
    [PermissionRequired("roles.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CloneRole(string id, [FromBody] CloneRoleRequest request)
    {
        var decryptedId = _idEncryption.Decrypt(id);
        if (decryptedId == Guid.Empty)
            return NotFound(new { error = "Invalid role ID" });

        var command = new CloneRoleCommand(
            decryptedId,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created(
            $"/api/roles/{result.Value}",
            new { id = _idEncryption.Encrypt(result.Value) }
        );
    }
}
