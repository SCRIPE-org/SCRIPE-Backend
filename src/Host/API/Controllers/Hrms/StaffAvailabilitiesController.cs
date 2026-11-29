using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// StaffAvailability management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("staff-availabilities")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffAvailabilitiesController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffAvailabilitiesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of staffAvailabilities
    /// </summary>
    [HttpGet]
    [PermissionRequired("staff-availabilities.view")]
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

        var query = new GetStaffAvailabilitiesQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get staffAvailability by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("staff-availabilities.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetStaffAvailabilityByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new staffAvailability
    /// </summary>
    [HttpPost]
    [PermissionRequired("staff-availabilities.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateStaffAvailabilityRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateStaffAvailabilityCommand(
            request.StaffMemberId,
            request.DayOfWeek,
            request.StartTime,
            request.EndTime,
            request.IsAvailable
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
    /// Update an existing staffAvailability
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("staff-availabilities.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateStaffAvailabilityRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateStaffAvailabilityCommand(
            id,
            request.StaffMemberId,
            request.DayOfWeek,
            request.StartTime,
            request.EndTime,
            request.IsAvailable
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a staffAvailability (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("staff-availabilities.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteStaffAvailabilityCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
