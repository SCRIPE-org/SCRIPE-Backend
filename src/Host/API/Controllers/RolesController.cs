using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Role;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AdminOnly]
public class RolesController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public RolesController(
        IMediator mediator,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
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
        [FromQuery] string? tenantId = null
    )
    {
        var query = new GetRolesQuery(page, pageSize, search, tenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get roles for a specific tenant by tenant ID
    /// </summary>
    [HttpGet("byTenantId/{tenantId}")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(PagedResult<RoleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRolesByTenantId(
        string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        var query = new GetRolesQuery(page, pageSize, search, tenantId);
        var result = await _mediator.Send(query);

        if (!result.IsSuccess)
        {
            if (result.Error.Code == "Forbidden")
                return Forbid();
            return BadRequest(new { error = result.Error.Message });
        }
        return Ok(result.Value);
    }

    /// <summary>
    /// Get roles belonging to the current user's tenant
    /// Returns system roles if user is a system admin (no tenant)
    /// </summary>
    [HttpGet("myTenantRoles")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(PagedResult<RoleResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetMyTenantRoles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        // Get tenant ID from current user's token
        var tenantId = _currentUser.TenantId;
        var encryptedTenantId = tenantId.HasValue ? _idEncryption.Encrypt(tenantId.Value) : null;
        
        var query = new GetRolesQuery(page, pageSize, search, encryptedTenantId);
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
            request.Name,
            request.Code,
            request.Description,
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
            request.Name,
            request.Description,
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
}
