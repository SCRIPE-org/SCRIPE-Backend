using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.User;
using global::Identity.Application.DTOs.User;
using global::Identity.Application.Queries.User;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// User management endpoints for CRUD, activation, unlocking, and bulk operations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[BelongsToModule("Identity")]
[API.Filters.Resource("users")]
[EnableRateLimiting("per-user")]
public sealed class UsersController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>Initializes a new instance of <see cref="UsersController"/>.</summary>
    public UsersController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get current user's profile
    /// </summary>
    [HttpGet("current")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentUser()
    {
        var query = new GetCurrentUserQuery();
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated list of users
    /// </summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("users.view")]
    [ProducesResponseType(typeof(PagedResult<UserListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetUsersQuery(page, pageSize, search, isActive, sortBy, sortDirection);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get user by ID
    /// </summary>
    [HttpGet("{id}")]
    [AdminOnly]
    [PermissionRequired("users.view")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUser(string id)
    {
        var query = new GetUserByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update user
    /// </summary>
    [HttpPut("{id}")]
    [AdminOnly]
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

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete user (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [AdminOnly]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var command = new DeleteUserCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Activate or deactivate user
    /// </summary>
    [HttpPatch("{id}/active")]
    [AdminOnly]
    [PermissionRequired("users.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetUserActive(string id, [FromBody] bool isActive)
    {
        var command = new SetUserActiveCommand(id, isActive);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Unlock a locked user account
    /// </summary>
    [HttpPost("{id}/unlock")]
    [AdminOnly]
    [PermissionRequired("users.unlock")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlockUser(
        string id,
        [FromBody(
            EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow
        )]
            UnlockUserRequest? request = null
    )
    {
        var command = new UnlockUserCommand(id, request?.Reason);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Optional payload when unlocking a user account.</summary>
    /// <param name="Reason">Optional administrative audit reason for unlocking the account.</param>
    public sealed record UnlockUserRequest(string? Reason = null);

    /// <summary>
    /// Activate selected users
    /// </summary>
    [HttpPost("bulk/activate")]
    [AdminOnly]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid user IDs provided.");
        var command = new BulkUpdateUsersStatusCommand(decryptedIds, true);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate selected users
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [AdminOnly]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid user IDs provided.");
        var command = new BulkUpdateUsersStatusCommand(decryptedIds, false);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete selected users (Soft Delete)
    /// </summary>
    [HttpPost("bulk/delete")]
    [AdminOnly]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid user IDs provided.");
        var command = new BulkDeleteUsersCommand(decryptedIds);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    private List<Guid> DecryptIds(IEnumerable<string> ids)
    {
        return ids.Select(id => _idEncryption.TryDecrypt(id) ?? Guid.Empty)
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Activate ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [AdminOnly]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkUpdateUsersStatusCommand(null, true, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [AdminOnly]
    [PermissionRequired("users.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkUpdateUsersStatusCommand(null, false, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete ALL matching users (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [AdminOnly]
    [PermissionRequired("users.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeleteAll([FromBody] BulkUsersFilterRequest filter)
    {
        var command = new BulkDeleteUsersCommand(null, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }
}
