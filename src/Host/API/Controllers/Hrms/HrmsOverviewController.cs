using System;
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
/// Operational executive overview dashboard endpoints for HR management
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/hrms-overview")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("hrms-overview")]
[Authorize]
[EnableRateLimiting("per-user")]
public class HrmsOverviewController : ControllerBase
{
    private readonly ISender _mediator;

    public HrmsOverviewController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get cohesive HR operational overview dashboard data
    /// </summary>
    [HttpGet]
    [PermissionRequired("hrms-overview.view")]
    public async Task<IActionResult> GetOverview(
        [FromQuery] DateOnly? asOfDate = null,
        [FromQuery] string? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetHrmsOverviewQuery(asOfDate, branchId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
