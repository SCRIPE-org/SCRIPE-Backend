using Core.Application.Authorization;
using Identity.Application.Commands.Permission;
using Identity.Application.DTOs.Permission;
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
                Core.Application.Common.ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message })
            };
        }

        return Created($"/api/permissions/{result.Value}", new { id = result.Value });
    }
}
