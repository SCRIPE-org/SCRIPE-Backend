using API.Extensions;
using Core.Application.Authorization;
using Core.Application.Common;
using global::Identity.Application.Commands.Tenant;
using global::Identity.Application.DTOs.Admin;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.DTOs.Role;
using global::Identity.Application.DTOs.Tenant;
using global::Identity.Application.Queries.Tenant;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Partial endpoints for <see cref="TenantsController"/> covering hierarchy trees, permissions, roles, and logo uploads.
/// </summary>
public sealed partial class TenantsController
{
    /// <summary>
    /// Gets the tenant hierarchy tree starting from an optional root tenant.
    /// </summary>
    /// <param name="rootTenantId">Optional encrypted root tenant identifier.</param>
    /// <returns>The hierarchical tree of tenants.</returns>
    [HttpGet("tree")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantHierarchy([FromQuery] string? rootTenantId = null)
    {
        var query = new GetTenantHierarchyQuery(rootTenantId);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets direct children tenants for the current user's tenant, or root-level tenants for system admins.
    /// </summary>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The direct child tenant nodes.</returns>
    [HttpGet("current-tenant/children")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantChildren(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5,
        [FromQuery] string? search = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCurrentTenantChildrenQuery(page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the current user's tenant and all descendant tenants for admin transfer targets.
    /// </summary>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The tenant subtree including the current tenant and descendants.</returns>
    [HttpGet("current-tenant/hierarchy")]
    [PermissionRequired("admins.transfer")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCurrentTenantHierarchy([FromQuery] string? search = null)
    {
        var query = new GetCurrentTenantHierarchyQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets available permissions when creating a child tenant.
    /// </summary>
    /// <param name="parentId">Optional parent tenant identifier.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The list of assignable permissions.</returns>
    [HttpGet("creation-permissions")]
    [PermissionRequired("tenants.create")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCreationPermissions(
        [FromQuery] string? parentId = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetAvailablePermissionsForTenantCreationQuery(
            ParentTenantId: parentId,
            Search: search
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets permissions available to a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The flat list of tenant permissions.</returns>
    [HttpGet("{id}/permissions")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantPermissions(
        string id,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantPermissionsQuery(TenantId: id, Search: search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets permissions available to a specific tenant grouped by module and category.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The grouped permission tree for the tenant.</returns>
    [HttpGet("{id}/permissions/grouped")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(List<PermissionModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantPermissionsGrouped(
        string id,
        [FromQuery] string? search = null
    )
    {
        var query = new GetTenantPermissionsGroupedQuery(TenantId: id, Search: search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets direct child tenants of a specific parent tenant.
    /// </summary>
    /// <param name="id">The encrypted parent tenant identifier.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>The direct child tenant nodes.</returns>
    [HttpGet("{id}/children")]
    [PermissionRequired("tenants.view_subTenants")]
    [ProducesResponseType(typeof(List<TenantTreeNode>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantChildren(string id, [FromQuery] string? search = null)
    {
        var query = new GetTenantChildrenQuery(id, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the count of descendant tenants for cascade delete warnings.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <returns>The total number of descendant tenants.</returns>
    [HttpGet("{id}/descendant-count")]
    [PermissionRequired("tenants.view")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDescendantCount(string id)
    {
        var result = await _mediator.Send(new GetTenantDescendantCountQuery(id));
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a paginated list of administrators belonging to a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>A paginated list of tenant administrators.</returns>
    [HttpGet("{id}/admins")]
    [PermissionRequired("tenants.view_admins")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantAdmins(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetTenantAdminsQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a paginated list of roles belonging to a specific tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The number of items per page, clamped to 1..100.</param>
    /// <param name="search">Optional search filter.</param>
    /// <returns>A paginated list of tenant roles.</returns>
    [HttpGet("{id}/roles")]
    [PermissionRequired("tenants.view_roles")]
    [ProducesResponseType(typeof(PagedResult<RoleListResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTenantRoles(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetTenantRolesQuery(id, page, pageSize, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the set of available permissions assigned to a tenant.
    /// </summary>
    /// <param name="id">The encrypted tenant identifier.</param>
    /// <param name="request">The permission assignment payload.</param>
    /// <returns>No content when permissions are updated.</returns>
    [HttpPut("{id}/permissions")]
    [PermissionRequired("tenants.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateTenantPermissions(
        string id,
        [FromBody] UpdateTenantPermissionsRequest request
    )
    {
        var command = new UpdateTenantPermissionsCommand(id, request.PermissionIds)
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
}
