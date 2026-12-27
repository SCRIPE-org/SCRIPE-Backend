using Academy.Application.Queries;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace API.Controllers;

/// <summary>
/// Academy Analytics and Reporting controller (A8).
/// Serves operational KPIs, deduplicated multi-sport counts, cohort utilization,
/// live session/attendance metrics, and governed operational CSV exports.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/analytics")]
[BelongsToModule("Academy")]
[Resource("academy-overview")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyAnalyticsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyAnalyticsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Gets source-backed operational metrics for Academy dashboards.
    /// Deduplicates unique athletes across multi-sport and enforces branch scoping.
    /// </summary>
    [HttpGet("operational-metrics")]
    [PermissionRequired("academy-overview.view")]
    [ProducesResponseType(typeof(AcademyOperationalMetricsWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOperationalMetrics(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? programId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? seasonId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        CancellationToken ct = default
    )
    {
        var query = new GetAcademyOperationalMetricsQuery(
            BranchId: branchId,
            ProgramId: programId,
            SeasonId: seasonId,
            FromUtc: fromUtc,
            ToUtc: toUtc
        );

        var result = await _mediator.Send(query, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapOperationalMetrics(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Governed operational export for approved datasets (athletes, enrollments, groups, trials).
    /// Enforces per-dataset PBAC gates, safeguarding field masking, branch boundaries, and CSV formula sanitization.
    /// </summary>
    [HttpGet("operational-export")]
    [PermissionRequired("academy-overview.view")]
    [EnableRateLimiting("export-heavy")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExportOperationalData(
        [FromQuery] string? dataset = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? programId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? seasonId = null,
        [FromQuery] string? format = null,
        [FromQuery] string? locale = null,
        CancellationToken ct = default
    )
    {
        var docFormat = ParseDocumentFormat(format);
        var query = new ExportAcademyOperationalReportQuery(
            Dataset: dataset ?? string.Empty,
            BranchId: branchId,
            ProgramId: programId,
            SeasonId: seasonId,
            Locale: string.IsNullOrWhiteSpace(locale) ? "en" : locale,
            Format: docFormat
        );

        var result = await _mediator.Send(query, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        Response.Headers.XContentTypeOptions = "nosniff";
        var export = result.Value;
        return File(export.Content, export.ContentType, export.FileName);
    }

    private static CoreDocumentFormat ParseDocumentFormat(string? format) =>
        format?.Trim().ToLowerInvariant() switch
        {
            "pdf" => CoreDocumentFormat.Pdf,
            "xlsx" => CoreDocumentFormat.Xlsx,
            _ => CoreDocumentFormat.Csv,
        };
}
