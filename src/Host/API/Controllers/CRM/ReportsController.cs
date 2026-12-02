using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CRM.Application.Queries.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// Scoped CRM commercial pipeline, lead conversion funnel, and win/loss analytics endpoints (SCRIPE-745).
/// Governed by D4/B Row-Level Security before aggregation, FLS masking, and currency bucket isolation.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/reports")]
[BelongsToModule("CRM")]
[Resource("crm.reports")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ReportsController : ControllerBase
{
    private readonly ISender _mediator;

    public ReportsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets D4-scoped commercial pipeline stage totals (grouped by currency), lead conversion funnel, and win/loss metrics.
    /// </summary>
    [HttpGet("pipeline")]
    [PermissionRequired("crm.reports.read")]
    public async Task<IActionResult> GetPipelineReport(
        [FromQuery] string? currencyCode = null,
        CancellationToken ct = default
    )
    {
        var query = new GetPipelineReportQuery(CurrencyCode: currencyCode);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
