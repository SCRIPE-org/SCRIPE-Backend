using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.User;
using global::Identity.Application.Queries.User;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// User management endpoints for CRUD, activation, unlocking, and bulk operations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]
[BelongsToModule("Identity")]
public class UsersController : ControllerBase
{
    private readonly ISender _mediator;

    public UsersController(ISender mediator)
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
        pageSize = Math.Min(pageSize, 100);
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

    /// <summary>
    /// Activate selected users
    /// </summary>
    [HttpPost("bulk/activate")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkUpdateUsersStatusCommand(ids, true);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Deactivate selected users
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkUpdateUsersStatusCommand(ids, false);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete selected users (Soft Delete)
    /// </summary>
    [HttpPost("bulk/delete")]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] IEnumerable<Guid> ids)
    {
        var command = new BulkDeleteUsersCommand(ids);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Activate ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkUpdateUsersStatusCommand(null, true, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Deactivate ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkUpdateUsersStatusCommand(null, false, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Delete ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeleteAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkDeleteUsersCommand(null, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }
}
