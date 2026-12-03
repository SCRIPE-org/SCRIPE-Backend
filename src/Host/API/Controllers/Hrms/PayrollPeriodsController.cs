using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Endpoints for managing payroll cycles and periods.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/payroll-periods")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("payroll")]
[Authorize]
[EnableRateLimiting("per-user")]
public class PayrollPeriodsController : ControllerBase
{
    private readonly ISender _mediator;

    public PayrollPeriodsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// List all payroll periods.
    /// </summary>
    [HttpGet]
    [PermissionRequired("payroll.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetPayrollPeriodsQuery(sortBy, sortDirection), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new payroll period.
    /// </summary>
    [HttpPost]
    [PermissionRequired("payroll.calculate")]
    public async Task<IActionResult> Create(
        [FromBody] CreatePayrollPeriodRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreatePayrollPeriodCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
