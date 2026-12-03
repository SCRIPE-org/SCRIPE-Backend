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

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("schedule-assignments")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ScheduleAssignmentsController : ControllerBase
{
    private readonly ISender _mediator;

    public ScheduleAssignmentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("schedule-assignments.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetStaffScheduleAssignmentsQuery(staffMemberId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("schedule-assignments.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateScheduleAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateScheduleAssignmentCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("schedule-assignments.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateScheduleAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateScheduleAssignmentCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("schedule-assignments.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteScheduleAssignmentCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("bulk")]
    [PermissionRequired("schedule-assignments.create")]
    public async Task<IActionResult> BulkAssign(
        [FromBody] BulkAssignScheduleRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new BulkAssignScheduleCommand(request), ct);
        return result.IsSuccess
            ? Ok(new { assignedCount = result.Value })
            : this.ErrorResult(result.Error);
    }
}
