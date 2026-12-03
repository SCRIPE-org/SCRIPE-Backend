using System.Threading;
using System.Threading.Tasks;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Overview;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Operational reporting endpoints for workforce census and expiring contracts
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/hrms-reports")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("hrms-reports")]
[Authorize]
[EnableRateLimiting("per-user")]
public class HrmsReportsController : ControllerBase
{
    private readonly ISender _mediator;

    public HrmsReportsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated workforce census report
    /// </summary>
    [HttpGet("workforce-census")]
    [PermissionRequired("hrms-reports.view")]
    public async Task<IActionResult> GetWorkforceCensus(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetWorkforceCensusReportQuery(
                page,
                pageSize,
                search,
                branchId,
                departmentId,
                status,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated expiring contracts report
    /// </summary>
    [HttpGet("expiring-contracts")]
    [PermissionRequired("hrms-reports.view")]
    public async Task<IActionResult> GetExpiringContracts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] int daysAhead = 60,
        [FromQuery] string? branchId = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var result = await _mediator.Send(
            new GetExpiringContractsReportQuery(
                page,
                pageSize,
                daysAhead,
                branchId,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
