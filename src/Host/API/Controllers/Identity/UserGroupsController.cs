using API.Extensions;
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
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// User Group management endpoints: CRUD, members, roles, and restrictions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[OperationalUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("user_groups")]
[EnableRateLimiting("per-user")]
public sealed partial class UserGroupsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>Initializes a new instance of <see cref="UserGroupsController"/>.</summary>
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
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetUserGroupsQuery(page, pageSize, tenantId, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get user groups for the current user's tenant
    /// </summary>
    [HttpGet("current-tenant")]
    [PermissionRequired("user_groups.view")]
    [ProducesResponseType(typeof(PagedResult<UserGroupListItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantGroups(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCurrentTenantUserGroupsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateUserGroup([FromBody] CreateUserGroupRequest request)
    {
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (tenantId is null || tenantId == Guid.Empty)
                return this.BadRequestError("Invalid tenant ID", ErrorCodes.InvalidId);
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

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetUserGroup),
            id => new { id },
            id => new { id }
        );
    }

    /// <summary>
    /// Create a user group for the current user's tenant
    /// </summary>
    [HttpPost("current-tenant")]
    [PermissionRequired("user_groups.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCurrentTenantGroup(
        [FromBody] CreateUserGroupRequest request
    )
    {
        var command = new CreateCurrentTenantUserGroupCommand(
            request.NameEn,
            request.NameAr,
            request.Code,
            request.DescriptionEn,
            request.DescriptionAr,
            request.RoleIds
        );

        var result = await _mediator.Send(command);

        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetUserGroup),
            id => new { id },
            id => new { id }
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
        )
        {
            RowVersion = request.RowVersion,
        };

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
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
        [FromQuery] bool cascadeUsers = false
    )
    {
        var command = new DeleteUserGroupCommand(id, cascadeUsers);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
