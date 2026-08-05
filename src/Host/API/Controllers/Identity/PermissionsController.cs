using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.Queries.Permission;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Permissions controller - READ ONLY
/// Permissions are seeded at startup and managed via database migrations.
/// Per RBAC design, admins can only view permissions (not create/update/delete).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class PermissionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IPermissionReader _permissionReader;
    private readonly IAdminPermissionCache _permissionCache;

    public PermissionsController(
        ISender mediator,
        IPermissionReader permissionReader,
        IAdminPermissionCache permissionCache
    )
    {
        _mediator = mediator;
        _permissionReader = permissionReader;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Get all permissions with optional filtering
    /// </summary>
    [HttpGet]
    [PermissionRequired("permissions.view")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPermissions(
        [FromQuery] string? category = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetPermissionsQuery(category, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get current user's assigned permissions with optional filtering
    /// </summary>
    [HttpGet("my")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPermissions(
        [FromQuery] string? category = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetMyPermissionsQuery(category, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get permission by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("permissions.view")]
    [ProducesResponseType(typeof(PermissionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPermission(string id)
    {
        var query = new GetPermissionByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get all permission categories
    /// </summary>
    [HttpGet("categories")]
    [PermissionRequired("permissions.view")]
    [ProducesResponseType(typeof(List<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCategories()
    {
        var query = new GetPermissionCategoriesQuery();
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get all permissions grouped by Module → Category.
    /// Backend-driven hierarchy — no client-side grouping needed.
    /// Used by the Permissions page.
    /// </summary>
    [HttpGet("grouped")]
    [PermissionRequired("permissions.view")]
    [ProducesResponseType(typeof(List<PermissionModuleGroup>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroupedPermissions([FromQuery] string? search = null)
    {
        var query = new GetGroupedPermissionsQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ─── Internal Cross-Module Endpoints (Microservices) ──────

    [HttpGet("internal/by-module/{moduleName}")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetPermissionIdsByModule(
        string moduleName,
        CancellationToken ct
    )
    {
        var ids = await _permissionReader.GetPermissionIdsByModuleAsync(moduleName, ct);
        return Ok(ids);
    }

    [HttpPost("internal/by-modules")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetPermissionIdsByModules(
        [FromBody] List<string> modules,
        CancellationToken ct
    )
    {
        var ids = await _permissionReader.GetPermissionIdsByModulesAsync(modules, ct);
        return Ok(ids);
    }

    [HttpGet("internal/admin/{adminId}/permissions")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetAdminPermissions(Guid adminId, CancellationToken ct)
    {
        var permissions = await _permissionCache.GetPermissionsAsync(adminId, ct);
        return Ok(permissions);
    }

    [HttpGet("internal/admin/{adminId}/roles")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetAdminRoles(Guid adminId, CancellationToken ct)
    {
        var roles = await _permissionCache.GetRolesAsync(adminId, ct);
        return Ok(roles);
    }

    [HttpGet("internal/admin/{adminId}/restricted-fields")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetAdminRestrictedFields(Guid adminId, CancellationToken ct)
    {
        var fields = await _permissionCache.GetRestrictedFieldsAsync(adminId, ct);
        return Ok(fields);
    }

    [HttpGet("internal/admin/{adminId}/permission-scopes")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetAdminPermissionScopes(Guid adminId, CancellationToken ct)
    {
        var scopes = await _permissionCache.GetPermissionScopesAsync(adminId, ct);
        return Ok(scopes);
    }

    [HttpGet("internal/admin/{adminId}/is-system-protected")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetAdminIsSystemProtected(Guid adminId, CancellationToken ct)
    {
        var isProtected = await _permissionCache.GetIsSystemProtectedAdminAsync(adminId, ct);
        return Ok(isProtected);
    }

    [HttpGet("internal/platform-only-codes")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetPlatformOnlyCodes(CancellationToken ct)
    {
        var codes = await _permissionCache.GetPlatformOnlyPermissionCodesAsync(ct);
        return Ok(codes);
    }
}
