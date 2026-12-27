using Analytics.Application.DTOs;
using Analytics.Application.Queries;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Read-only operator view over the Analytics Event Foundation: the append-only
/// metric-event stream and its daily operational projection. Events are recorded
/// in-process by other modules via <c>IAnalyticsRecorder</c> — there is no public
/// write endpoint (analytics facts are not user-authored), so this controller
/// exposes queries only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/analytics")]
[BelongsToModule("Analytics")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class AnalyticsMetricsController : ControllerBase
{
    private readonly ISender _mediator;

    public AnalyticsMetricsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get a paginated slice of the recorded metric-event stream, most recent
    /// first, optionally filtered by event name.
    /// </summary>
    [HttpGet("events")]
    [PermissionRequired("analytics-events.view")]
    [ProducesResponseType(typeof(PagedResult<AnalyticsEventResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEvents(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? eventName = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var result = await _mediator.Send(
            new GetAnalyticsEventsQuery(page, pageSize, eventName),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get the daily operational-projection buckets for one event name over an
    /// inclusive UTC date range.
    /// </summary>
    [HttpGet("daily-metrics")]
    [PermissionRequired("analytics-events.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<AnalyticsDailyMetricResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetDailyMetrics(
        [FromQuery] string eventName,
        [FromQuery] DateTime from,
        [FromQuery] DateTime to,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetDailyMetricsQuery(eventName, from, to), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
