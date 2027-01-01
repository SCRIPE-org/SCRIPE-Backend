using API.Extensions;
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
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Permissions controller - READ ONLY
/// Permissions are seeded at startup and managed via database migrations.
/// Per RBAC design, users can only view permissions (not create/update/delete).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[OperationalUserOnly]
[BelongsToModule("Identity")]
[API.Filters.Resource("permissions")]
[EnableRateLimiting("per-user")]
public sealed class PermissionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IPermissionReader _permissionReader;
    private readonly IUserPermissionCache _permissionCache;

    /// <summary>Initializes a new instance of <see cref="PermissionsController"/>.</summary>
    public PermissionsController(
        ISender mediator,
        IPermissionReader permissionReader,
        IUserPermissionCache permissionCache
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get current user's assigned permissions with optional filtering
    /// </summary>
    [HttpGet("effective")]
    [ProducesResponseType(typeof(List<PermissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEffectivePermissions(
        [FromQuery] string? category = null,
        [FromQuery] string? search = null
    )
    {
        var query = new GetEffectivePermissionsQuery(category, search);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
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

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ─── Internal Cross-Module Endpoints (Microservices) ──────

    /// <summary>Internal service endpoint retrieving permission IDs for a module.</summary>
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

    /// <summary>Internal service endpoint retrieving permission IDs across multiple modules.</summary>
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

    /// <summary>
    /// Internal tenant-bound API key creator authority endpoint for split-host callers.
    /// Verifies active creator, active tenant, and creator-to-tenant binding atomically;
    /// fails closed with <c>503</c> when Identity authority cannot be established locally.
    /// </summary>
    [HttpGet("internal/tenant/{tenantId:guid}/creator/{creatorId:guid}/api-key-authority")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    [ProducesResponseType(typeof(CreatorAuthorityResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CreatorAuthorityResult), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetApiKeyCreatorAuthority(
        Guid tenantId,
        Guid creatorId,
        CancellationToken ct
    )
    {
        var resolver = HttpContext?.RequestServices.GetService<ICreatorSecurityAuthorityResolver>();
        if (resolver is not ILocalCreatorSecurityAuthorityResolver localResolver)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                CreatorAuthorityResult.Unavailable()
            );
        }

        var authority = await localResolver.ResolveForApiKeyAsync(tenantId, creatorId, ct);
        return authority.Status == CreatorAuthorityStatus.Unavailable
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, authority)
            : Ok(authority);
    }

    /// <summary>Internal service endpoint retrieving cached permissions for an operational user.</summary>
    [HttpGet("internal/user/{userId}/permissions")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetUserPermissions(Guid userId, CancellationToken ct)
    {
        var permissions = await _permissionCache.GetPermissionsAsync(userId, ct);
        return Ok(permissions);
    }

    /// <summary>Internal service endpoint retrieving cached role codes for an operational user.</summary>
    [HttpGet("internal/user/{userId}/roles")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetUserRoles(Guid userId, CancellationToken ct)
    {
        var roles = await _permissionCache.GetRolesAsync(userId, ct);
        return Ok(roles);
    }

    /// <summary>Internal service endpoint retrieving restricted fields for an operational user.</summary>
    [HttpGet("internal/user/{userId}/restricted-fields")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetUserRestrictedFields(Guid userId, CancellationToken ct)
    {
        var fields = await _permissionCache.GetRestrictedFieldsAsync(userId, ct);
        return Ok(fields);
    }

    /// <summary>Internal service endpoint retrieving permission scope overrides for an operational user.</summary>
    [HttpGet("internal/user/{userId}/permission-scopes")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetUserPermissionScopes(Guid userId, CancellationToken ct)
    {
        var scopes = await _permissionCache.GetPermissionScopesAsync(userId, ct);
        return Ok(scopes);
    }

    /// <summary>Internal service endpoint checking whether an operational user is system-protected.</summary>
    [HttpGet("internal/user/{userId}/is-system-protected")]
    [AllowAnonymous]
    [InternalServiceOnly]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> GetUserIsSystemProtected(Guid userId, CancellationToken ct)
    {
        var isProtected = await _permissionCache.GetIsSystemProtectedUserAsync(userId, ct);
        return Ok(isProtected);
    }

    /// <summary>Internal service endpoint retrieving platform-only permission codes.</summary>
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
