using Entitlements.Application.Queries.Analytics.ExportAnalytics;
using Entitlements.Application.Queries.Analytics.GenerateAnalyticsReport;
using Entitlements.Application.Queries.Analytics.GetCohortAnalysis;
using Entitlements.Application.Queries.Analytics.GetLtvByEdition;
using Entitlements.Application.Queries.Analytics.GetMrrMovement;
using Entitlements.Application.Queries.Analytics.GetReportPreference;
using Entitlements.Application.Queries.Analytics.GetRevenueAnalytics;
using Entitlements.Application.Queries.Analytics.GetRevenueForecast;
using Entitlements.Application.Queries.Analytics.GetTenantHealthById;
using Entitlements.Application.Queries.Analytics.GetTenantHealthScores;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Revenue Analytics API — MRR movement, cohort retention, LTV, forecasting,
/// tenant health scores, export, and scheduled reports.
/// Part of the Entitlements module.
/// </summary>
[ApiController]
[Route("api/v{version:apiVersion}/analytics")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class AnalyticsController(
    ISender mediator,
    IIdEncryptionService idEncryption
) : ControllerBase
{
    // ── Overview ────────────────────────────────────────────────

    /// <summary>
    /// Get analytics overview KPIs with date range filter.
    /// TenantId = null → platform-wide analytics.
    /// </summary>
    [HttpGet("overview")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(AnalyticsOverviewResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(tenantId);
        }

        var result = await mediator.Send(
            new GetRevenueAnalyticsQuery(from, to, decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── MRR Movement ───────────────────────────────────────────

    /// <summary>
    /// Get MRR movement waterfall by month (new, expansion, contraction, churn, reactivation).
    /// </summary>
    [HttpGet("mrr-movement")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(MrrMovementResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMrrMovement(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(tenantId);
        }

        var result = await mediator.Send(
            new GetMrrMovementQuery(from, to, decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── Cohort Retention ───────────────────────────────────────

    /// <summary>
    /// Get tenant cohort retention matrix.
    /// </summary>
    [HttpGet("cohort")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(CohortAnalysisResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCohortAnalysis(
        [FromQuery] DateTime? cohortStart = null,
        [FromQuery] DateTime? cohortEnd = null,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(tenantId);
        }

        var result = await mediator.Send(
            new GetCohortAnalysisQuery(cohortStart, cohortEnd, decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── LTV by Edition ─────────────────────────────────────────

    /// <summary>
    /// Get LTV prediction per edition.
    /// </summary>
    [HttpGet("ltv")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(LtvAnalysisResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLtvByEdition(
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(tenantId);
        }

        var result = await mediator.Send(
            new GetLtvByEditionQuery(decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── Revenue Forecast ───────────────────────────────────────

    /// <summary>
    /// Get MRR projection (3/6/12 months) with confidence band.
    /// </summary>
    [HttpGet("forecast")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(RevenueForecastResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForecast(
        [FromQuery] int forecastMonths = 6,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(tenantId);
        }

        var result = await mediator.Send(
            new GetRevenueForecastQuery(forecastMonths, decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── Tenant Health Scores ───────────────────────────────────

    /// <summary>
    /// Get paginated tenant health scores with risk level filtering.
    /// </summary>
    [HttpGet("health")]
    [PermissionRequired("revenue_analytics.view_health")]
    [ProducesResponseType(typeof(TenantHealthScoresPagedResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHealthScores(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDesc = true,
        [FromQuery] decimal? minHealthScore = null,
        [FromQuery] decimal? maxHealthScore = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await mediator.Send(
            new GetTenantHealthScoresQuery(page, pageSize, sortBy, sortDesc, minHealthScore, maxHealthScore), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get detailed health breakdown for a single tenant.
    /// </summary>
    [HttpGet("health/{tenantId}")]
    [PermissionRequired("revenue_analytics.view_health")]
    [ProducesResponseType(typeof(TenantHealthScoreResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHealthById(
        string tenantId,
        CancellationToken ct = default)
    {
        var decryptedTenantId = idEncryption.Decrypt(tenantId);
        var result = await mediator.Send(
            new GetTenantHealthByIdQuery(decryptedTenantId), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    // ── Report Preferences ─────────────────────────────────────

    /// <summary>
    /// Get the current admin's analytics report preference.
    /// </summary>
    [HttpGet("report-preference")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(ReportPreferenceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReportPreference(
        CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetReportPreferenceQuery(), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Update the current admin's analytics report preference.
    /// </summary>
    [HttpPut("report-preference")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(ReportPreferenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateReportPreference(
        [FromBody] UpdateReportPreferenceRequest request,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new UpdateReportPreferenceCommand(
                request.Cadence,
                request.Email,
                request.IncludeTenantBreakdown,
                request.IncludeCohortAnalysis,
                request.IncludeHealthScores,
                request.IncludeForecasting,
                request.Currency
            ), ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    // ── Export ──────────────────────────────────────────────────────

    /// <summary>
    /// Export analytics data in requested format (CSV, Excel, PDF).
    /// </summary>
    [HttpPost("export")]
    [PermissionRequired("revenue_analytics.export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(
        [FromBody] ExportAnalyticsRequest request,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(request.TenantId);
        }

        var result = await mediator.Send(
            new ExportAnalyticsCommand(
                request.Format,
                request.From,
                request.To,
                decryptedTenantId,
                request.IncludeMrrMovement,
                request.IncludeCohort,
                request.IncludeHealth,
                request.IncludeForecast
            ), ct);

        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error.Message });

        var format = (request.Format ?? "csv").ToLowerInvariant();
        var (contentType, ext) = format switch
        {
            "excel" or "xlsx" => ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "xlsx"),
            "pdf" => ("application/pdf", "pdf"),
            _ => ("text/csv", "csv"),
        };
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return File(result.Value, contentType, $"analytics-export-{timestamp}.{ext}");
    }

    // ── Generate Report ────────────────────────────────────────────

    /// <summary>
    /// Generate on-demand analytics PDF report.
    /// </summary>
    [HttpPost("generate-report")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GenerateReport(
        [FromBody] GenerateAnalyticsReportRequest request,
        CancellationToken ct = default)
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            decryptedTenantId = idEncryption.Decrypt(request.TenantId);
        }

        var result = await mediator.Send(
            new GenerateAnalyticsReportCommand(
                request.From,
                request.To,
                decryptedTenantId,
                request.Currency
            ), ct);

        if (!result.IsSuccess)
            return BadRequest(new { error = result.Error.Message });

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return File(result.Value, "application/pdf", $"analytics-report-{timestamp}.pdf");
    }
}

