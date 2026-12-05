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
/// Work Schedule management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("work-schedules")]
[Authorize]
[EnableRateLimiting("per-user")]
public class WorkSchedulesController : ControllerBase
{
    private readonly ISender _mediator;

    public WorkSchedulesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of work schedules
    /// </summary>
    [HttpGet]
    [PermissionRequired("work-schedules.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var query = new GetWorkSchedulesQuery(
            page,
            pageSize,
            search,
            isActive,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get work schedule by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("work-schedules.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetWorkScheduleByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new work schedule
    /// </summary>
    [HttpPost]
    [PermissionRequired("work-schedules.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateWorkScheduleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateWorkScheduleCommand(
            request.Code,
            request.Name,
            request.Description,
            request.GraceLateMinutes,
            request.GraceEarlyDepartureMinutes,
            request.Days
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
    /// Update an existing work schedule
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("work-schedules.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateWorkScheduleRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateWorkScheduleCommand(
            id,
            request.Name,
            request.Description,
            request.IsActive,
            request.GraceLateMinutes,
            request.GraceEarlyDepartureMinutes,
            request.Days
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a work schedule (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("work-schedules.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteWorkScheduleCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
