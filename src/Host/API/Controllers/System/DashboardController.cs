using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using global::Identity.Application.Queries.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Tenant-scoped dashboard endpoints for system overview KPIs, login activity, security summaries, and exports.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public sealed class DashboardController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardController"/> class.
    /// </summary>
    /// <param name="mediator">The AstraFlow mediator sender.</param>
    public DashboardController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets dashboard KPI summary counts for users, customer accounts, tenants, roles, and logins.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The dashboard summary KPIs.</returns>
    [HttpGet("summary")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(DashboardSummaryResponse), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDashboardSummaryQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets daily login activity chart points for successful and failed attempts.
    /// </summary>
    /// <param name="days">Lookback window in days, clamped to 1..365.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>A time-series list of daily login activity points.</returns>
    [HttpGet("login-activity")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(IReadOnlyList<LoginActivityPoint>), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetLoginActivity(
        [FromQuery] int days = 30,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        var result = await _mediator.Send(new GetLoginActivityQuery(days), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets recent entity changes (creates, updates, and deletes).
    /// </summary>
    /// <param name="limit">Maximum number of items to return, clamped to 1..100.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>A list of recent audit log summaries.</returns>
    [HttpGet("recent-changes")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(IReadOnlyList<AuditLogListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecentChanges(
        [FromQuery] int limit = 10,
        CancellationToken ct = default
    )
    {
        limit = Math.Clamp(limit, 1, 100);
        var result = await _mediator.Send(new GetRecentChangesQuery(limit), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets event type distribution counts for dashboard charts.
    /// </summary>
    /// <param name="days">Lookback window in days, clamped to 1..365.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Event type distribution counts.</returns>
    [HttpGet("event-distribution")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EventTypeCount>), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetEventDistribution(
        [FromQuery] int days = 30,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        var result = await _mediator.Send(new GetEventTypeDistributionQuery(days), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets security events summary covering failed logins, lockouts, and access denials.
    /// </summary>
    /// <param name="days">Lookback window in days, clamped to 1..90.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>A list of security event summaries.</returns>
    [HttpGet("security-events")]
    [PermissionRequired("security.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SecurityEventSummary>), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetSecurityEvents(
        [FromQuery] int days = 7,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 90);
        var result = await _mediator.Send(new GetSecurityEventsQuery(days), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets top blocked IP addresses ordered by failed login attempts.
    /// </summary>
    /// <param name="days">Lookback window in days, clamped to 1..365.</param>
    /// <param name="limit">Maximum number of IP entries to return, clamped to 1..50.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>A list of top blocked IP summaries.</returns>
    [HttpGet("top-blocked-ips")]
    [PermissionRequired("security.view")]
    [ProducesResponseType(typeof(IReadOnlyList<BlockedIPSummary>), StatusCodes.Status200OK)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetTopBlockedIPs(
        [FromQuery] int days = 30,
        [FromQuery] int limit = 10,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        limit = Math.Clamp(limit, 1, 50);
        var result = await _mediator.Send(new GetTopBlockedIPsQuery(days, limit), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ──────────────────────────────────────────────────────────
    //  Export Endpoints
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// Exports overview dashboard data (KPIs and recent changes) as CSV, Excel, or PDF.
    /// </summary>
    /// <param name="format">Export format (csv, excel, or pdf).</param>
    /// <param name="dateFrom">Optional UTC start date filter.</param>
    /// <param name="dateTo">Optional UTC end date filter.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The generated overview export file.</returns>
    [HttpGet("export/overview"), EnableRateLimiting("export-heavy")]
    [PermissionRequired("dashboard.view")]
    [PermissionRequired("audit.export")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportOverview(
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ExportDashboardOverviewQuery(format, dateFrom, dateTo),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Exports analytics data (tenant metrics, login trends, and distributions) as CSV, Excel, or PDF.
    /// </summary>
    /// <param name="format">Export format (csv, excel, or pdf).</param>
    /// <param name="dateFrom">Optional UTC start date filter.</param>
    /// <param name="dateTo">Optional UTC end date filter.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The generated analytics export file.</returns>
    [HttpGet("export/analytics"), EnableRateLimiting("export-heavy")]
    [PermissionRequired("dashboard.view")]
    [PermissionRequired("audit.export")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportAnalytics(
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ExportDashboardAnalyticsQuery(format, dateFrom, dateTo),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Exports security telemetry (threats, failed logins, and blocked IPs) as CSV, Excel, or PDF.
    /// </summary>
    /// <param name="format">Export format (csv, excel, or pdf).</param>
    /// <param name="dateFrom">Optional UTC start date filter.</param>
    /// <param name="dateTo">Optional UTC end date filter.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The generated security export file.</returns>
    [HttpGet("export/security"), EnableRateLimiting("export-heavy")]
    [PermissionRequired("security.view")]
    [PermissionRequired("audit.export")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ExportSecurity(
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? dateFrom = null,
        [FromQuery] DateTime? dateTo = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ExportDashboardSecurityQuery(format, dateFrom, dateTo),
            ct
        );
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    // ──────────────────────────────────────────────────────────
    //  Subscription Analytics
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// Gets full subscription analytics including MRR, ARR, revenue breakdowns, and churn.
    /// </summary>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>The subscription analytics dashboard summary.</returns>
    [HttpGet("subscriptions")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(
        typeof(Entitlements.Application.DTOs.SubscriptionDashboardResponse),
        StatusCodes.Status200OK
    )]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetSubscriptionDashboard(CancellationToken ct = default)
    {
        var query = new GetSubscriptionDashboardQuery();
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
