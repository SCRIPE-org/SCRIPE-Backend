using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Abstractions;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.Queries.Role;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Role management endpoints for CRUD, permission assignment, cloning, and tenant-scoped roles.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[OperationalUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("roles")]
[EnableRateLimiting("per-user")]
public sealed partial class RolesController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>Initializes a new instance of <see cref="RolesController"/>.</summary>
    public RolesController(
        ISender mediator,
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
        [FromQuery] string? tenantId = null,
        [FromQuery] bool strict = false,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetRolesQuery(
            page,
            pageSize,
            search,
            tenantId,
            strict,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // NOTE: byTenantId/{tenantId} endpoint removed - use GET /api/Tenants/{id}/roles instead

    /// <summary>
    /// Get roles belonging to the current user's tenant
    /// - Super user (TenantId = null): returns system roles (TenantId = null)
    /// - Tenant user: returns only their tenant's roles
    /// </summary>
    [HttpGet("current-tenant")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(PagedResult<RoleListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetCurrentTenantRoles(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCurrentTenantRolesQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get available permissions for role assignment in current user's tenant
    /// - Super user: returns ALL permissions
    /// - Tenant user: returns only their tenant's permission pool
    /// </summary>
    [HttpGet("current-tenant/available-permissions")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantAvailablePermissions(
        [FromQuery] string? category = null
    )
    {
        var query = new GetCurrentTenantAvailablePermissionsQuery(category);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get available permissions for role assignment grouped by Module → Category.
    /// - Super user: full catalog grouped
    /// - Tenant user: tenant's permission pool grouped
    /// Backend-driven hierarchy — no client-side grouping needed.
    /// Used by the Role Detail page permission tree.
    /// </summary>
    [HttpGet("current-tenant/available-permissions/grouped")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(List<PermissionModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantAvailablePermissionsGrouped(
        [FromQuery] string? search = null
    )
    {
        var query = new GetCurrentTenantAvailablePermissionsGroupedQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get count of operational users assigned to this role
    /// Used for delete warning dialog
    /// </summary>
    [HttpGet("{id}/user-count")]
    [PermissionRequired("roles.view")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserCount(string id)
    {
        var result = await _mediator.Send(new GetRoleUserCountQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
