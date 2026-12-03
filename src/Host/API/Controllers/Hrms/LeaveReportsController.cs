using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Leave Reports and Analytics endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("leave-reports")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LeaveReportsController : ControllerBase
{
    private readonly ISender _mediator;

    public LeaveReportsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get annual leave balance summary and utilization report
    /// </summary>
    [HttpGet("summary")]
    [PermissionRequired("leave-reports.view")]
    public async Task<IActionResult> GetSummaryReport(
        [FromQuery] int? year = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var query = new GetLeaveBalancesSummaryReportQuery(
            targetYear,
            branchId,
            departmentId,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get upcoming approved leaves calendar report
    /// </summary>
    [HttpGet("upcoming")]
    [PermissionRequired("leave-reports.view")]
    public async Task<IActionResult> GetUpcomingApprovedLeaves(
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var query = new GetUpcomingApprovedLeavesQuery(
            fromDate,
            toDate,
            branchId,
            departmentId,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
