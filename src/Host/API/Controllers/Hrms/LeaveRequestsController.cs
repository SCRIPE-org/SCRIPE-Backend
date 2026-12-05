using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Leave Request and Approval workflow management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("leave-requests")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LeaveRequestsController : ControllerBase
{
    private readonly ISender _mediator;

    public LeaveRequestsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of leave requests with flexible status, staff, and date range filters
    /// </summary>
    [HttpGet]
    [PermissionRequired("leave-requests.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? leaveTypeId = null,
        [FromQuery] LeaveRequestStatus? status = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetLeaveRequestsQuery(
                StaffMemberId: staffMemberId,
                BranchId: branchId,
                LeaveTypeId: leaveTypeId,
                Status: status,
                FromDate: fromDate,
                ToDate: toDate,
                Page: page,
                PageSize: pageSize,
                SortBy: sortBy,
                SortDirection: sortDirection
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get leave request details by encrypted ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("leave-requests.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetLeaveRequestByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Submit a new leave request
    /// </summary>
    [HttpPost]
    [PermissionRequired("leave-requests.create")]
    public async Task<IActionResult> Submit(
        [FromBody] CreateLeaveRequestRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new SubmitLeaveRequestCommand(request), ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Approve a pending leave request and atomically debit leave balance
    /// </summary>
    [HttpPost("{id}/approve")]
    [PermissionRequired("leave-requests.approve")]
    public async Task<IActionResult> Approve(
        string id,
        [FromBody] ApproveLeaveRequestRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ApproveLeaveRequestCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Reject a pending leave request with documented justification
    /// </summary>
    [HttpPost("{id}/reject")]
    [PermissionRequired("leave-requests.reject")]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] RejectLeaveRequestRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RejectLeaveRequestCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Cancel an approved or pending leave request, reverting any balance debits
    /// </summary>
    [HttpPost("{id}/cancel")]
    [PermissionRequired("leave-requests.cancel")]
    public async Task<IActionResult> Cancel(
        string id,
        [FromBody] CancelLeaveRequestRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CancelLeaveRequestCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Calculate schedule-aware chargeable working days and date breakdown preview
    /// </summary>
    [HttpPost("calculate-working-days")]
    [PermissionRequired("leave-requests.view")]
    public async Task<IActionResult> CalculateWorkingDays(
        [FromBody] CalculateLeaveWorkingDaysRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CalculateLeaveWorkingDaysQuery(
                request.StaffMemberId,
                request.StartDate,
                request.EndDate,
                request.BranchId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
