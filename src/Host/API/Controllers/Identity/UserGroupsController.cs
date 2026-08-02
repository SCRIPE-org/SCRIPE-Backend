using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.UserGroup;
using global::Identity.Application.DTOs.UserGroup;
using global::Identity.Application.Queries.UserGroup;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// User Group management endpoints: CRUD, members, roles, and restrictions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class UserGroupsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public UserGroupsController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    // ═══════════════════════════════════════════════════════════
    // QUERIES
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Get paginated list of user groups (filterable by tenant, search, active status)
    /// </summary>
    [HttpGet]
    [PermissionRequired("user_groups.view")]
    [ProducesResponseType(typeof(PagedResult<UserGroupListItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserGroups(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? tenantId = null,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetUserGroupsQuery(page, pageSize, tenantId, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get user groups for the current user's tenant
    /// </summary>
    [HttpGet("myTenantGroups")]
    [PermissionRequired("user_groups.view")]
    [ProducesResponseType(typeof(PagedResult<UserGroupListItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyTenantGroups(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var query = new GetMyTenantUserGroupsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get user group by ID with full details (members, roles, restrictions)
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("user_groups.view")]
    [ProducesResponseType(typeof(UserGroupDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserGroup(string id)
    {
        var query = new GetUserGroupByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get user groups by tenant ID (lightweight, for tenant detail tab)
    /// </summary>
    [HttpGet("byTenantId/{tenantId}")]
    [PermissionRequired("user_groups.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<UserGroupListItemResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetByTenantId(string tenantId)
    {
        var query = new GetUserGroupsByTenantQuery(tenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════
    // COMMANDS — CRUD
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// Create a new user group (with explicit TenantId)
    /// </summary>
    [HttpPost]
    [PermissionRequired("user_groups.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateUserGroup([FromBody] CreateUserGroupRequest request)
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return BadRequest(new { error = "Invalid tenant ID" });
        }

        var command = new CreateUserGroupCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            request.RoleIds,
            tenantId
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

        return CreatedAtAction(
            nameof(GetUserGroup),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Create a user group for the current user's tenant
    /// </summary>
    [HttpPost("createForMyTenant")]
    [PermissionRequired("user_groups.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateForMyTenant([FromBody] CreateUserGroupRequest request)
    {
        var command = new CreateUserGroupForMyTenantCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            request.RoleIds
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

        return CreatedAtAction(
            nameof(GetUserGroup),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing user group
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUserGroup(
        string id,
        [FromBody] UpdateUserGroupRequest request
    )
    {
        var command = new UpdateUserGroupCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.DescriptionEn,
            request.DescriptionAr,
            request.RoleIds,
            request.IsActive
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete a user group (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("user_groups.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUserGroup(
        string id,
        [FromQuery] bool cascadeAdmins = false
    )
    {
        var command = new DeleteUserGroupCommand(id, cascadeAdmins);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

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
        var command = new AddMembersToGroupCommand(groupId, request.AdminIds);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Remove a member (admin) from a user group
    /// </summary>
    [HttpDelete("{groupId}/members/{adminId}")]
    [PermissionRequired("user_groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(string groupId, string adminId)
    {
        var command = new RemoveMemberFromGroupCommand(groupId, adminId);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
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
        var command = new SetGroupRolesCommand(groupId, request.RoleIds);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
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

        var command = new SetGroupRestrictionsCommand(groupId, restrictions);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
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
            new BulkUpdateUserGroupsStatusCommand(request.Ids, true, request.CascadeAdmins)
        );
        return ToBulkActionResult(result);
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
            new BulkUpdateUserGroupsStatusCommand(request.Ids, false, request.CascadeAdmins)
        );
        return ToBulkActionResult(result);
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
            new BulkDeleteUserGroupsCommand(request.Ids, request.CascadeAdmins)
        );
        return ToBulkActionResult(result);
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
            new BulkUpdateAllUserGroupsStatusCommand(filter, true, filter.CascadeAdmins)
        );
        return ToBulkActionResult(result);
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
            new BulkUpdateAllUserGroupsStatusCommand(filter, false, filter.CascadeAdmins)
        );
        return ToBulkActionResult(result);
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
            new BulkDeleteAllUserGroupsCommand(filter, filter.CascadeAdmins)
        );
        return ToBulkActionResult(result);
    }

    private static IActionResult ToBulkActionResult(Result<int> result)
    {
        if (result.IsSuccess)
            return new OkObjectResult(result.Value);

        return result.Error.Type switch
        {
            ErrorType.Forbidden => new ObjectResult(new { error = result.Error.Message })
            {
                StatusCode = StatusCodes.Status403Forbidden,
            },
            ErrorType.Validation => new BadRequestObjectResult(
                new { error = result.Error.Message }
            ),
            _ => new BadRequestObjectResult(new { error = result.Error.Message }),
        };
    }
}
