using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Commands.Admin;
using Identity.Application.DTOs.Admin;
using Identity.Application.Queries.Admin;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AdminOnly]  // Only admins can access this controller
public class AdminsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AdminsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of admins
    /// </summary>
    [HttpGet]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(PagedResult<AdminListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAdmins(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null)
    {
        var query = new GetAdminsQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get admin by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("admins.view")]
    [ProducesResponseType(typeof(AdminResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAdmin(string id)
    {
        var query = new GetAdminByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create new admin
    /// </summary>
    [HttpPost]
    [PermissionRequired("admins.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateAdmin([FromBody] CreateAdminRequest request)
    {
        var command = new CreateAdminCommand(
            request.Username,
            request.Password,
            request.FirstName,
            request.LastName,
            request.Email,
            request.PhoneNumber,
            request.Notes
        );

        var result = await _mediator.Send(command);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message })
            };
        }

        return CreatedAtAction(nameof(GetAdmin), new { id = result.Value }, new { id = result.Value });
    }
}
