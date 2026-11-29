using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// StaffMember management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("staff-members")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffMembersController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffMembersController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of staffMembers
    /// </summary>
    [HttpGet]
    [PermissionRequired("staff-members.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetStaffMembersQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get staffMember by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("staff-members.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetStaffMemberByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new staffMember
    /// </summary>
    [HttpPost]
    [PermissionRequired("staff-members.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateStaffMemberRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateStaffMemberCommand(
            request.IdentityUserId,
            request.FirstName,
            request.LastName,
            request.Email,
            request.JobTitle,
            request.IsActive
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing staffMember
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("staff-members.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateStaffMemberRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateStaffMemberCommand(
            id,
            request.IdentityUserId,
            request.FirstName,
            request.LastName,
            request.Email,
            request.JobTitle,
            request.IsActive
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a staffMember (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("staff-members.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteStaffMemberCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
