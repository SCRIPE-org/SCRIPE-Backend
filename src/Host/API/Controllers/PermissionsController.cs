using Core.Application.Authorization;
using Identity.Application.Commands.Permission;
using Identity.Application.DTOs.Permission;
using Identity.Application.Queries.Permission;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AdminOnly]
public class PermissionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public PermissionsController(IMediator mediator)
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
    /// Create a new permission (dynamic RBAC)
    /// </summary>
    [HttpPost]
    [PermissionRequired("permissions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreatePermission([FromBody] CreatePermissionRequest request)
    {
        var command = new CreatePermissionCommand(
            request.Resource,
            request.Action,
            request.Description,
            request.Category,
            request.DefaultScope,
            request.DisplayOrder
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/permissions/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Update a permission
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("permissions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePermission(
        string id,
        [FromBody] UpdatePermissionRequest request
    )
    {
        var command = new UpdatePermissionCommand(
            id,
            request.Description,
            request.Category,
            request.DefaultScope,
            request.DisplayOrder
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete a permission
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("permissions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePermission(string id)
    {
        var command = new DeletePermissionCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
