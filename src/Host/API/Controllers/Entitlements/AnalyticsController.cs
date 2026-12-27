using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;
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
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/analytics")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("revenue_analytics")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class AnalyticsController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    // ── Overview ────────────────────────────────────────────────

    /// <summary>
    /// Get analytics overview KPIs with date range filter.
    /// TenantId = null → platform-wide analytics.
    /// </summary>
    [HttpGet("overview")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(AnalyticsOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetRevenueAnalyticsQuery(from, to, tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── MRR Movement ───────────────────────────────────────────

    /// <summary>
    /// Get MRR movement waterfall by month (new, expansion, contraction, churn, reactivation).
    /// </summary>
    [HttpGet("mrr-movement")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(MrrMovementResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMrrMovement(
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetMrrMovementQuery(from, to, tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── Cohort Retention ───────────────────────────────────────

    /// <summary>
    /// Get tenant cohort retention matrix.
    /// </summary>
    [HttpGet("cohort")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(CohortAnalysisResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCohortAnalysis(
        [FromQuery] DateTime? cohortStart = null,
        [FromQuery] DateTime? cohortEnd = null,
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetCohortAnalysisQuery(cohortStart, cohortEnd, tenantId),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── LTV by Edition ─────────────────────────────────────────

    /// <summary>
    /// Get LTV prediction per edition.
    /// </summary>
    [HttpGet("ltv")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(LtvAnalysisResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLtvByEdition(
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetLtvByEditionQuery(tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── Revenue Forecast ───────────────────────────────────────

    /// <summary>
    /// Get MRR projection (3/6/12 months) with confidence band.
    /// </summary>
    [HttpGet("forecast")]
    [PermissionRequired("revenue_analytics.view")]
    [ProducesResponseType(typeof(RevenueForecastResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetForecast(
        [FromQuery] int forecastMonths = 6,
        [FromQuery]
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetRevenueForecastQuery(forecastMonths, tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── Tenant Health Scores ───────────────────────────────────

    /// <summary>
    /// Get paginated tenant health scores with risk level filtering.
    /// </summary>
    [HttpGet("health")]
    [PermissionRequired("revenue_analytics.view_health")]
    [ProducesResponseType(typeof(TenantHealthScoresPagedResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetHealthScores(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? sortBy = null,
        [FromQuery] bool sortDesc = true,
        [FromQuery] decimal? minHealthScore = null,
        [FromQuery] decimal? maxHealthScore = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await mediator.Send(
            new GetTenantHealthScoresQuery(
                page,
                pageSize,
                sortBy,
                sortDesc,
                minHealthScore,
                maxHealthScore
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get detailed health breakdown for a single tenant.
    /// </summary>
    [HttpGet("health/{tenantId}")]
    [PermissionRequired("revenue_analytics.view_health")]
    [ProducesResponseType(typeof(TenantHealthScoreResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetHealthById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid tenantId,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetTenantHealthByIdQuery(tenantId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── Report Preferences ─────────────────────────────────────

    /// <summary>
    /// Get the current user's analytics report preference.
    /// </summary>
    [HttpGet("report-preference")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(ReportPreferenceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReportPreference(CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetReportPreferenceQuery(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update the current user's analytics report preference.
    /// </summary>
    [HttpPut("report-preference")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(ReportPreferenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateReportPreference(
        [FromBody] UpdateReportPreferenceRequest request,
        CancellationToken ct = default
    )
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
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // ── Export ──────────────────────────────────────────────────────

    /// <summary>
    /// Export analytics data in requested format (CSV, Excel, PDF).
    /// </summary>
    [HttpPost("export")]
    [PermissionRequired("revenue_analytics.export")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Export(
        [FromBody] ExportAnalyticsRequest request,
        CancellationToken ct = default
    )
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
                return this.BadRequestError("Invalid tenant ID.");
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
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var format = (request.Format ?? "csv").ToLowerInvariant();
        var (contentType, ext) = format switch
        {
            "excel" or "xlsx" => (
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "xlsx"
            ),
            "pdf" => ("application/pdf", "pdf"),
            _ => ("text/csv", "csv"),
        };
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value, contentType, $"analytics-export-{timestamp}.{ext}");
    }

    // ── Generate Report ────────────────────────────────────────────

    /// <summary>
    /// Generate on-demand analytics PDF report.
    /// </summary>
    [HttpPost("generate-report")]
    [PermissionRequired("revenue_analytics.manage_reports")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GenerateReport(
        [FromBody] GenerateAnalyticsReportRequest request,
        CancellationToken ct = default
    )
    {
        Guid? decryptedTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            decryptedTenantId = idEncryption.TryDecrypt(request.TenantId);
            if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
                return this.BadRequestError("Invalid tenant ID.");
        }

        var result = await mediator.Send(
            new GenerateAnalyticsReportCommand(
                request.From,
                request.To,
                decryptedTenantId,
                request.Currency
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        return File(result.Value, "application/pdf", $"analytics-report-{timestamp}.pdf");
    }
}
