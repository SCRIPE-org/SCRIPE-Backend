using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Commands.User;
using Identity.Application.DTOs.User;
using Identity.Application.Queries.User;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[AdminOnly]
public class UsersController : ControllerBase
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of users
    /// </summary>
    [HttpGet]
    [PermissionRequired("users.view")]
    [ProducesResponseType(typeof(PagedResult<UserListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null
    )
    {
        var query = new GetUsersQuery(page, pageSize, search, isActive);
        var result = await _mediator.Send(query);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get user by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("users.view")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUser(string id)
    {
        var query = new GetUserByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update user
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUser(string id, [FromBody] UpdateUserRequest request)
    {
        var command = new UpdateUserCommand(
            id,
            request.FirstName,
            request.LastName,
            request.MiddleName,
            request.BirthDate,
            request.Gender,
            request.Country,
            request.Government,
            request.City,
            request.Notes
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete user (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var command = new DeleteUserCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Activate or deactivate user
    /// </summary>
    [HttpPatch("{id}/active")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetUserActive(string id, [FromBody] bool isActive)
    {
        var command = new SetUserActiveCommand(id, isActive);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Unlock a locked user account
    /// </summary>
    [HttpPost("{id}/unlock")]
    [PermissionRequired("users.unlock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlockUser(string id)
    {
        var command = new UnlockUserCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
