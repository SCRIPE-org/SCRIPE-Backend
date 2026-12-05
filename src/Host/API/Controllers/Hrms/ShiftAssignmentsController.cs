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
[API.Filters.Resource("shift-assignments")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ShiftAssignmentsController : ControllerBase
{
    private readonly ISender _mediator;

    public ShiftAssignmentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("shift-assignments.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        [FromQuery] DateOnly startDate,
        [FromQuery] DateOnly endDate,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetStaffShiftAssignmentsQuery(
                staffMemberId,
                startDate,
                endDate,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("shift-assignments.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateShiftAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateShiftAssignmentCommand(request), ct);
        return result.IsSuccess ? Ok(new { id = result.Value }) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("shift-assignments.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateShiftAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateShiftAssignmentCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("shift-assignments.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteShiftAssignmentCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("bulk")]
    [PermissionRequired("shift-assignments.create")]
    public async Task<IActionResult> BulkAssign(
        [FromBody] BulkAssignShiftRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new BulkAssignShiftCommand(request), ct);
        return result.IsSuccess
            ? Ok(new { assignedCount = result.Value })
            : this.ErrorResult(result.Error);
    }
}
