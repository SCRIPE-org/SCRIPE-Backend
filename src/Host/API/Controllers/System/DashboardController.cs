using Microsoft.AspNetCore.RateLimiting;
using API.Extensions;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Queries.Dashboard;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Core.Application.Common;
namespace API.Controllers;

/// <summary>
/// Dashboard endpoints for system overview, login activity, and KPIs.
/// All endpoints are tenant-scoped via IDataScopeService.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize]
[BelongsToModule("System")]
[EnableRateLimiting("per-user")]
public class DashboardController : ControllerBase
{
    private readonly ISender _mediator;

    public DashboardController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get dashboard KPI summary (total admins, users, tenants, roles, login counts)
    /// </summary>
    [HttpGet("summary")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(DashboardSummaryResponse), StatusCodes.Status200OK)]
    [ResponseCache(Duration = 30, VaryByHeader = "Authorization,X-Tenant-Context")]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDashboardSummaryQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get login activity chart data (success/failed logins per day)
    /// </summary>
    [HttpGet("login-activity")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(IReadOnlyList<LoginActivityPoint>), StatusCodes.Status200OK)]
    [ResponseCache(
        Duration = 60,
        VaryByHeader = "Authorization,X-Tenant-Context",
        VaryByQueryKeys = ["days"]
    )]
    public async Task<IActionResult> GetLoginActivity(
        [FromQuery] int days = 30,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        var result = await _mediator.Send(new GetLoginActivityQuery(days), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get recent entity changes (creates, updates, deletes)
    /// </summary>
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
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get event type distribution for pie charts
    /// </summary>
    [HttpGet("event-distribution")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(typeof(IReadOnlyList<EventTypeCount>), StatusCodes.Status200OK)]
    [ResponseCache(
        Duration = 60,
        VaryByHeader = "Authorization,X-Tenant-Context",
        VaryByQueryKeys = ["days"]
    )]
    public async Task<IActionResult> GetEventDistribution(
        [FromQuery] int days = 30,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        var result = await _mediator.Send(new GetEventTypeDistributionQuery(days), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get security events summary (failed logins, lockouts, access denied)
    /// </summary>
    [HttpGet("security-events")]
    [PermissionRequired("security.view")]
    [ProducesResponseType(typeof(IReadOnlyList<SecurityEventSummary>), StatusCodes.Status200OK)]
    [ResponseCache(
        Duration = 30,
        VaryByHeader = "Authorization,X-Tenant-Context",
        VaryByQueryKeys = ["days"]
    )]
    public async Task<IActionResult> GetSecurityEvents(
        [FromQuery] int days = 7,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 90);
        var result = await _mediator.Send(new GetSecurityEventsQuery(days), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get top blocked IPs (most failed login attempts)
    /// </summary>
    [HttpGet("top-blocked-ips")]
    [PermissionRequired("security.view")]
    [ProducesResponseType(typeof(IReadOnlyList<BlockedIPSummary>), StatusCodes.Status200OK)]
    [ResponseCache(
        Duration = 60,
        VaryByHeader = "Authorization,X-Tenant-Context",
        VaryByQueryKeys = ["days", "limit"]
    )]
    public async Task<IActionResult> GetTopBlockedIPs(
        [FromQuery] int days = 30,
        [FromQuery] int limit = 10,
        CancellationToken ct = default
    )
    {
        days = Math.Clamp(days, 1, 365);
        limit = Math.Clamp(limit, 1, 50);
        var result = await _mediator.Send(new GetTopBlockedIPsQuery(days, limit), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    // ──────────────────────────────────────────────────────────
    //  Export Endpoints
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// Export overview dashboard data (KPIs + recent changes) as CSV/Excel/PDF.
    /// </summary>
    [HttpGet("export/overview")]
    [PermissionRequired("dashboard.view")]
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

        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Export analytics data (tenant metrics, login trends, distributions) as CSV/Excel/PDF.
    /// </summary>
    [HttpGet("export/analytics")]
    [PermissionRequired("dashboard.view")]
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

        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>
    /// Export security data (threats, failed logins, blocked IPs) as CSV/Excel/PDF.
    /// </summary>
    [HttpGet("export/security")]
    [PermissionRequired("security.view")]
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

        return File(result.Value.Data, result.Value.ContentType, result.Value.FileName);
    }

    // ──────────────────────────────────────────────────────────
    //  Subscription Analytics
    // ──────────────────────────────────────────────────────────

    /// <summary>
    /// Get full subscription analytics dashboard (MRR, ARR, revenue breakdowns, churn).
    /// Requires Entitlements module to be deployed (returns empty data if not).
    /// </summary>
    [HttpGet("subscriptions")]
    [PermissionRequired("dashboard.view")]
    [ProducesResponseType(
        typeof(Entitlements.Application.DTOs.SubscriptionDashboardResponse),
        StatusCodes.Status200OK
    )]
    [ResponseCache(Duration = 60, VaryByHeader = "Authorization")]
    public async Task<IActionResult> GetSubscriptionDashboard(CancellationToken ct = default)
    {
        var query = new GetSubscriptionDashboardQuery();
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }
}
