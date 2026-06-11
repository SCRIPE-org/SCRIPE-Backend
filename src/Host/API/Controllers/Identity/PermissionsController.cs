
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.DTOs.Permission;
using global::Identity.Application.Queries.Permission;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;

using Core.Application.Common;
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

    public PermissionsController(ISender mediator)
    {
        _mediator = mediator;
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
    public async Task<IActionResult> GetGroupedPermissions(
        [FromQuery] string? search = null
    )
    {
        var query = new GetGroupedPermissionsQuery(search);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }
}

