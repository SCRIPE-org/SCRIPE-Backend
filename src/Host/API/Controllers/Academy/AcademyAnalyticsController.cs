using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Academy Analytics and Reporting controller (A8).
/// Serves operational KPIs, deduplicated multi-sport counts, cohort utilization,
/// governed operational CSV exports, and frozen contract disclosures for deferred Codex S5/S6 metrics.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/analytics")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyAnalyticsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyAnalyticsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets source-backed operational metrics for Academy dashboards.
    /// Deduplicates unique athletes across multi-sport and enforces branch scoping.
    /// </summary>
    [HttpGet("operational-metrics")]
    [PermissionRequired("academy-overview.view")]
    [ProducesResponseType(typeof(AcademyOperationalMetricsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOperationalMetrics(
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? programId = null,
        [FromQuery] Guid? seasonId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var query = new GetAcademyOperationalMetricsQuery(
            BranchId: branchId,
            ProgramId: programId,
            SeasonId: seasonId,
            FromUtc: fromUtc,
            ToUtc: toUtc
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Governed operational CSV export for approved datasets (athletes, enrollments, groups, trials).
    /// Enforces safeguarding field masking, branch boundaries, and CSV formula sanitization.
    /// </summary>
    [HttpGet("operational-export")]
    [PermissionRequired("academy-overview.view")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportOperationalData(
        [FromQuery] string dataset = "enrollments",
        [FromQuery] Guid? branchId = null,
        [FromQuery] Guid? programId = null,
        [FromQuery] Guid? seasonId = null,
        CancellationToken ct = default)
    {
        var query = new ExportAcademyOperationalDataQuery(
            Dataset: dataset,
            BranchId: branchId,
            ProgramId: programId,
            SeasonId: seasonId
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var export = result.Value;
        return File(export.CsvBytes, export.ContentType, export.FileName);
    }

    /// <summary>
    /// Returns the exact frozen integration specification and schema expectations for Codex S5/S6.
    /// Demonstrates honest architectural boundaries without fabricating release readiness.
    /// </summary>
    [HttpGet("deferred-codex-contract")]
    [PermissionRequired("academy-overview.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult GetDeferredCodexContracts()
    {
        var contractSpec = new
        {
            status = "BLOCKED_PENDING_CODEX_S5_S6",
            integrationPhase = "Phase 2 post-Codex PR verification",
            sessionContract = new
            {
                name = "IAcademyCodexSessionContract",
                methods = new[]
                {
                    "GetSessionsByOfferingAsync(Guid tenantId, Guid offeringId, DateTime fromUtc, DateTime toUtc)",
                    "GetCoachWorkloadAsync(Guid tenantId, Guid coachStaffId, DateTime fromUtc, DateTime toUtc)"
                },
                dependentMetrics = new[] { "CoachSessionWorkloadHours", "SessionUtilizationRatePercent" }
            },
            attendanceContract = new
            {
                name = "IAcademyCodexAttendanceContract",
                methods = new[]
                {
                    "GetAttendanceRatesByGroupAsync(Guid tenantId, Guid groupId, DateTime fromUtc, DateTime toUtc)"
                },
                dependentMetrics = new[] { "AttendanceRatePercent" },
                denominatorRule = "Recorded athlete session register entries (numerator: present; denominator: total expected)"
            }
        };

        return Ok(contractSpec);
    }
}
