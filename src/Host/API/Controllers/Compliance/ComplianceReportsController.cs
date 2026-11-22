using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Reports;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Reports;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance reports management endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/reports")]
[BelongsToModule("Compliance")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class ComplianceReportsController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEnc
) : ControllerBase
{
    /// <summary>List generated compliance reports.</summary>
    [HttpGet]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReports(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        // Cross-tenant by design: Super Admin passes null to see every tenant's reports (plus
        // platform-level ones) -- same pattern as ComplianceDsrController.GetDsrList /
        // ComplianceDashboardController.GetDashboard. Previously this coalesced a Super Admin's
        // missing TenantId to Guid.Empty, which matched no report's TenantId at all.
        var tenantId = currentUser.IsSuperAdmin ? (Guid?)null : currentUser.TenantId;
        var result = await mediator.Send(
            new GetComplianceReportsQuery(tenantId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a single compliance report by ID.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(typeof(ComplianceReportResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetReportById(string id, CancellationToken ct)
    {
        var reportId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (reportId == Guid.Empty)
            return this.BadRequestError("Invalid report ID format.");
        var result = await mediator.Send(new GetComplianceReportByIdQuery(reportId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Download a generated compliance report in the requested format.
    /// Supports: csv (default), json, xlsx, pdf.
    /// Returns 409 if the report is not yet Ready.
    /// Controller responsibility: decrypt ID, redirect if blob URL exists, otherwise delegate entirely.
    /// </summary>
    [HttpGet("{id}/download")]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadReport(
        string id,
        [FromQuery] string format = "csv",
        CancellationToken ct = default
    )
    {
        var reportId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (reportId == Guid.Empty)
            return this.BadRequestError("Invalid report ID format.");

        // If a real blob URL exists, redirect without building anything (Phase 2 / blob storage)
        var peek = await mediator.Send(new GetComplianceReportByIdQuery(reportId), ct);
        if (!peek.IsSuccess)
            return this.ErrorResult(peek.Error);
        if (!string.IsNullOrEmpty(peek.Value.FileUrl))
            return Redirect(peek.Value.FileUrl);

        // All format logic lives in the handler — controller is a pure dispatcher
        var tenantIdEnc = idEnc.Encrypt(currentUser.TenantId ?? Guid.Empty);
        var query = new DownloadComplianceReportQuery(reportId, tenantIdEnc, format);
        var result = await mediator.Send(query, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Generate an on-demand compliance report (async — background job completes it).</summary>
    [HttpPost("generate")]
    [PermissionRequired("compliance_reports.generate")]
    [ProducesResponseType(typeof(object), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GenerateReport(
        [FromBody] GenerateReportRequest request,
        CancellationToken ct
    )
    {
        // No coalescing to Guid.Empty: a genuine platform-level caller (no TenantId) generates a
        // real global report (see ComplianceReport.TenantId), not a fake Guid.Empty-tenant one.
        var tenantId = currentUser.TenantId;
        var command = new GenerateComplianceReportCommand(
            tenantId,
            request.ReportType,
            request.RegulationCode,
            request.PeriodStart,
            request.PeriodEnd
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Accepted(
                new
                {
                    id = result.Value,
                    message = "Report generation queued. Refresh in a few moments.",
                    status = "Pending",
                }
            )
            : this.ErrorResult(result.Error);
    }
}
