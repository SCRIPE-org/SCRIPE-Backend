using Asp.Versioning;
using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Consent;
using Compliance.Application.Queries.Dashboard;
using Compliance.Application.Queries.DataInventory;
using Compliance.Application.Queries.Dsr;
using Compliance.Application.Queries.Regulations;
using Compliance.Application.Queries.Reports;
using Compliance.Application.Queries.Retention;
using Compliance.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Compliance;

/// <summary>
/// Compliance management endpoints — regulations, consent, DSR workflow, retention, data inventory, reports.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance")]
[BelongsToModule("Compliance")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class ComplianceController(IMediator mediator, ICurrentUser currentUser, IIdEncryptionService idEnc) : ControllerBase
{
    // ── Regulation Profiles ──────────────────────────────────────────────────────

    /// <summary>Get all active regulation profiles (GDPR, CCPA, etc.)</summary>
    [HttpGet("regulations")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(List<RegulationProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulations(CancellationToken ct)
    {
        var result = await mediator.Send(new GetRegulationsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get regulation by ID including consent purposes.</summary>
    [HttpGet("regulations/{id}")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(RegulationProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulationById(string id, CancellationToken ct)
    {
        // Accepts encrypted ID or regulation code (handled inside the query handler)
        var result = await mediator.Send(new GetRegulationByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    // ── Consent Management ───────────────────────────────────────────────────────

    /// <summary>Record a consent grant or withdrawal for the authenticated subject.</summary>
    [HttpPost("consent")]
    [PermissionRequired("compliance_consent.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RecordConsent(
        [FromBody] RecordConsentRequest request,
        CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var subjectId = currentUser.Id;

        // Decrypt encrypted PurposeId from frontend before passing to domain
        var decryptedPurposeId = idEnc.TryDecrypt(request.PurposeId)
            ?? (Guid.TryParse(request.PurposeId, out var pGuid) ? pGuid : Guid.Empty);

        var command = new RecordConsentCommand(
            TenantId: tenantId,
            SubjectType: SubjectType.Admin,
            SubjectId: subjectId ?? Guid.Empty,
            PurposeId: decryptedPurposeId,
            Action: request.Action,
            ConsentVersion: request.ConsentVersion,
            IpAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent: Request.Headers.UserAgent.ToString(),
            CollectionMethod: request.CollectionMethod
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get the current user's consent status across all purposes.</summary>
    [HttpGet("consent/me")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<ConsentStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyConsent(CancellationToken ct)
    {
        var subjectId = currentUser.Id ?? Guid.Empty;
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var query = new GetMyConsentQuery(subjectId, SubjectType.Admin, tenantId);
        var result = await mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Admin: view a specific subject's full consent history.</summary>
    [HttpGet("consent/{subjectId}")]
    [PermissionRequired("compliance_consent.view")]
    [ProducesResponseType(typeof(List<ConsentStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubjectConsent(string subjectId, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var decryptedSubjectId = idEnc.TryDecrypt(subjectId) ?? (Guid.TryParse(subjectId, out var g) ? g : Guid.Empty);
        var query = new GetMyConsentQuery(decryptedSubjectId, SubjectType.Admin, tenantId);
        var result = await mediator.Send(query, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get consent analytics — opt-in rates per purpose.</summary>
    [HttpGet("consent/analytics")]
    [PermissionRequired("compliance_consent.view_analytics")]
    [ProducesResponseType(typeof(ConsentAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetConsentAnalytics(CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetConsentAnalyticsQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ── Data Subject Requests ────────────────────────────────────────────────────

    /// <summary>Admin: submit a DSR on behalf of a data subject.</summary>
    [HttpPost("dsr")]
    [PermissionRequired("compliance_dsr.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitDsr(
        [FromBody] SubmitDsrRequest request,
        CancellationToken ct = default)
    {
        var command = new SubmitDsrCommand(
            TenantId: currentUser.TenantId ?? Guid.Empty,
            SubjectType: request.SubjectType ?? SubjectType.Admin,
            SubjectId: request.SubjectId ?? currentUser.Id ?? Guid.Empty,
            SubjectEmail: request.SubjectEmail ?? currentUser.GetClaim("email") ?? string.Empty,
            RequestType: request.RequestType,
            RegulationCode: request.RegulationCode,
            RequesterNotes: request.RequesterNotes
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/compliance/dsr/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Self-service: authenticated user submits a DSR for their own data.</summary>
    [HttpPost("dsr/me")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<IActionResult> SubmitDsrSelf(
        [FromBody] SubmitDsrRequest request,
        CancellationToken ct)
    {
        var command = new SubmitDsrCommand(
            TenantId: currentUser.TenantId ?? Guid.Empty,
            SubjectType: SubjectType.Admin,
            SubjectId: currentUser.Id ?? Guid.Empty,
            SubjectEmail: currentUser.GetClaim("email") ?? currentUser.Username ?? string.Empty,
            RequestType: request.RequestType,
            RegulationCode: request.RegulationCode,
            RequesterNotes: request.RequesterNotes
        );

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/compliance/dsr/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get paginated list of DSRs with filters.</summary>
    [HttpGet("dsr")]
    [PermissionRequired("compliance_dsr.view")]
    [ProducesResponseType(typeof(PagedResult<DsrListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDsrList(
        [FromQuery] DsrStatus? status,
        [FromQuery] DsrRequestType? requestType,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = currentUser.IsSuperAdmin ? (Guid?)null : currentUser.TenantId;
        var result = await mediator.Send(new GetDsrListQuery(tenantId, status, requestType, page, pageSize, search), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get full DSR detail including status history and module executions.</summary>
    [HttpGet("dsr/{id}")]
    [PermissionRequired("compliance_dsr.view")]
    [ProducesResponseType(typeof(DsrDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDsrById(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var result = await mediator.Send(new GetDsrByIdQuery(dsrId), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Admin: approve or reject a DSR.</summary>
    [HttpPost("dsr/{id}/review")]
    [PermissionRequired("compliance_dsr.review")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReviewDsr(string id, [FromBody] ReviewDsrRequest request, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var command = new ReviewDsrCommand(dsrId, request.IsApproved, currentUser.Id ?? Guid.Empty, request.Resolution);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Nuclear gate: confirm erasure with password + email code verification.</summary>
    [HttpPost("dsr/{id}/confirm-erasure")]
    [PermissionRequired("compliance_dsr.execute")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ConfirmErasure(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var result = await mediator.Send(new ConfirmErasureCommand(dsrId, currentUser.Id ?? Guid.Empty), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Download DSR export file via time-limited session-bound URL.</summary>
    [HttpGet("dsr/{id}/download")]
    [PermissionRequired("compliance_dsr.view")]
    public async Task<IActionResult> DownloadExport(string id, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var dsr = await mediator.Send(new GetDsrByIdQuery(dsrId), ct);
        if (!dsr.IsSuccess) return NotFound(new { error = dsr.Error.Message });
        if (string.IsNullOrEmpty(dsr.Value.ExportFileUrl))
            return NotFound(new { error = "Export not yet available. Please wait for processing to complete." });
        return Redirect(dsr.Value.ExportFileUrl);
    }

    /// <summary>Cancel a pending or approved DSR.</summary>
    [HttpPost("dsr/{id}/cancel")]
    [PermissionRequired("compliance_dsr.cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelDsr(string id, [FromBody] string? reason, CancellationToken ct)
    {
        var dsrId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var result = await mediator.Send(new CancelDsrCommand(dsrId, currentUser.Id ?? Guid.Empty, reason), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ── Retention Policies ───────────────────────────────────────────────────────

    /// <summary>Get tenant's retention policies.</summary>
    [HttpGet("retention")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionPolicyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionPolicies(CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetRetentionPoliciesQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update a retention policy (within guardrails).</summary>
    [HttpPut("retention")]
    [PermissionRequired("compliance_retention.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateRetentionPolicy(
        [FromBody] UpdateRetentionPolicyRequest request,
        CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        // Decrypt encrypted PolicyId from frontend before passing to domain
        var policyId = idEnc.TryDecrypt(request.PolicyId)
            ?? (Guid.TryParse(request.PolicyId, out var polGuid) ? polGuid : Guid.Empty);
        var command = new UpdateRetentionPolicyCommand(
            tenantId, policyId, request.RetentionDays, request.ExpiryAction, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get retention job execution history.</summary>
    [HttpGet("retention/executions")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionExecutionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionExecutions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetRetentionExecutionsQuery(tenantId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ── Data Inventory ───────────────────────────────────────────────────────────

    /// <summary>Get PII field registry across all modules.</summary>
    [HttpGet("data-inventory")]
    [PermissionRequired("compliance_data_inventory.view")]
    [ProducesResponseType(typeof(List<DataInventoryItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDataInventory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await mediator.Send(new GetDataInventoryQuery(page, pageSize, search), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ── Compliance Dashboard ─────────────────────────────────────────────────────

    /// <summary>Get compliance dashboard KPIs.</summary>
    [HttpGet("dashboard")]
    [PermissionRequired("compliance_dashboard.view")]
    [ProducesResponseType(typeof(ComplianceDashboardResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken ct)
    {
        var tenantId = currentUser.IsSuperAdmin ? (Guid?)null : currentUser.TenantId;
        var result = await mediator.Send(new GetComplianceDashboardQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Export a compliance dashboard summary (CSV/XLSX).</summary>
    [HttpGet("dashboard/export")]
    [PermissionRequired("compliance_dashboard.export")]
    [ProducesResponseType(StatusCodes.Status501NotImplemented)]
    public Task<IActionResult> ExportDashboard(CancellationToken ct)
    {
        // Dashboard export is a future feature — background PDF generation
        return Task.FromResult<IActionResult>(StatusCode(StatusCodes.Status501NotImplemented,
            new { message = "Dashboard export is not yet available. This feature is planned for a future release." }));
    }

    // ── Compliance Reports ───────────────────────────────────────────────────────

    /// <summary>List generated compliance reports.</summary>
    [HttpGet("reports")]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReports(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetComplianceReportsQuery(tenantId, page, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a single compliance report by ID.</summary>
    [HttpGet("reports/{id}")]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(typeof(ComplianceReportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReportById(string id, CancellationToken ct)
    {
        var reportId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);
        var result = await mediator.Send(new GetComplianceReportByIdQuery(reportId), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Download a generated compliance report in the requested format.
    /// Supports: csv (default), json, xlsx, pdf.
    /// Returns 409 if the report is not yet Ready.
    /// Controller responsibility: decrypt ID, redirect if blob URL exists, otherwise delegate entirely.
    /// </summary>
    [HttpGet("reports/{id}/download")]
    [PermissionRequired("compliance_reports.view")]
    public async Task<IActionResult> DownloadReport(
        string id,
        [FromQuery] string format = "csv",
        CancellationToken ct = default)
    {
        var reportId = idEnc.TryDecrypt(id) ?? (Guid.TryParse(id, out var g) ? g : Guid.Empty);

        // If a real blob URL exists, redirect without building anything (Phase 2 / blob storage)
        var peek = await mediator.Send(new GetComplianceReportByIdQuery(reportId), ct);
        if (!peek.IsSuccess) return NotFound(new { error = peek.Error.Message });
        if (!string.IsNullOrEmpty(peek.Value.FileUrl)) return Redirect(peek.Value.FileUrl);

        // All format logic lives in the handler — controller is a pure dispatcher
        var tenantIdEnc = idEnc.Encrypt(currentUser.TenantId ?? Guid.Empty);
        var query = new DownloadComplianceReportQuery(reportId, tenantIdEnc, format);
        var result = await mediator.Send(query, ct);

        if (!result.IsSuccess)
            return result.Error.Code == "Error.Validation"
                ? Conflict(new { error = result.Error.Message, status = "Pending" })
                : NotFound(new { error = result.Error.Message });

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    /// <summary>Generate an on-demand compliance report (async — background job completes it).</summary>
    [HttpPost("reports/generate")]
    [PermissionRequired("compliance_reports.generate")]
    [ProducesResponseType(typeof(object), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> GenerateReport([FromBody] GenerateReportRequest request, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var command = new GenerateComplianceReportCommand(
            tenantId, request.ReportType, request.RegulationCode,
            request.PeriodStart, request.PeriodEnd);

        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? Accepted(new { id = result.Value, message = "Report generation queued. Refresh in a few moments.", status = "Pending" })
            : BadRequest(new { error = result.Error.Message });
    }
}
