using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>Multi-dimensional expense overview and financial reconciliation reports.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/expense-reports")]
[BelongsToModule("Finance")]
[API.Filters.Resource("finance.expense-reports")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public sealed class ExpenseReportsController : ControllerBase
{
    private readonly ISender _mediator;

    public ExpenseReportsController(ISender mediator) => _mediator = mediator;

    [HttpGet]
    [PermissionRequired("finance.expense-reports.view")]
    [ProducesResponseType(typeof(ExpenseReportsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReports(
        [FromQuery] string? legalEntityId = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? departmentId = null,
        [FromQuery] DateOnly? dateFrom = null,
        [FromQuery] DateOnly? dateTo = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetExpenseReportsQuery(legalEntityId, categoryId, branchId, departmentId, dateFrom, dateTo),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
