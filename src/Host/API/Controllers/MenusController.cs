using Core.Application.Authorization;
using Identity.Application.Commands.Menu;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Menu management endpoints.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MenusController : ControllerBase
{
    private readonly IMediator _mediator;

    public MenusController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get menu items for the current authenticated admin.
    /// Returns filtered menu tree based on permissions and tenant scope.
    /// </summary>
    [HttpGet("my")]
    [Authorize]
    [ProducesResponseType(typeof(MyMenuResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyMenu()
    {
        var result = await _mediator.Send(new GetMyMenuQuery());

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

        return Ok(new
        {
            statusCode = 200,
            message = "Success",
            data = result.Value,
            errors = (object?)null
        });
    }

    /// <summary>
    /// Create a new menu item (Admin only).
    /// </summary>
    [HttpPost]
    [AdminOnly]
    [PermissionRequired("menus.create")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateMenuItemRequest request)
    {
        var command = new CreateMenuItemCommand(
            request.Slug,
            request.Name,
            request.Href,
            request.Icon,
            request.Order,
            request.ParentMenuItemId,
            request.Resource,
            request.TenantScopeJson,
            request.FeatureFlag
        );

        var result = await _mediator.Send(command);

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

        return CreatedAtAction(nameof(GetMyMenu), new { id = result.Value }, new
        {
            statusCode = 201,
            message = "Menu item created",
            data = new { id = result.Value },
            errors = (object?)null
        });
    }

    /// <summary>
    /// Update an existing menu item (Admin only).
    /// </summary>
    [HttpPut("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("menus.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateMenuItemRequest request)
    {
        var command = new UpdateMenuItemCommand(
            id,
            request.Slug,
            request.Name,
            request.Href,
            request.Icon,
            request.Order,
            request.ParentMenuItemId,
            request.Resource,
            request.TenantScopeJson,
            request.FeatureFlag,
            request.IsActive
        );

        var result = await _mediator.Send(command);

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

        return Ok(new
        {
            statusCode = 200,
            message = "Menu item updated",
            errors = (object?)null
        });
    }

    /// <summary>
    /// Delete a menu item (Admin only). Soft-delete.
    /// </summary>
    [HttpDelete("{id:guid}")]
    [AdminOnly]
    [PermissionRequired("menus.delete")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _mediator.Send(new DeleteMenuItemCommand(id));

        if (result.IsFailure)
            return BadRequest(new { message = result.Error.Message });

        return Ok(new
        {
            statusCode = 200,
            message = "Menu item deleted",
            errors = (object?)null
        });
    }
}
