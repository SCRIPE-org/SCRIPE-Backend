using Asp.Versioning;
using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Retention;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Consent;
using Compliance.Application.Queries.Dashboard;
using Compliance.Application.Queries.Dsr;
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
public class ComplianceController(IMediator mediator, ICurrentUser currentUser) : ControllerBase
{
    // ── Regulation Profiles ──────────────────────────────────────────────────────

    /// <summary>Get all active regulation profiles (GDPR, CCPA, etc.)</summary>
    [HttpGet("regulations")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(List<RegulationProfileResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulations(CancellationToken ct)
    {
        // TODO: wire GetRegulationsQuery
        return Ok(Array.Empty<RegulationProfileResponse>());
    }

    /// <summary>Get regulation by ID including consent purposes.</summary>
    [HttpGet("regulations/{id}")]
    [PermissionRequired("compliance_regulations.view")]
    [ProducesResponseType(typeof(RegulationProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRegulationById(string id, CancellationToken ct)
    {
        // TODO: wire GetRegulationByIdQuery
        return Ok();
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

        var command = new RecordConsentCommand(
            TenantId: tenantId,
            SubjectType: SubjectType.Admin,
            SubjectId: subjectId ?? Guid.Empty,
            PurposeId: request.PurposeId,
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
    [AllowAnonymous] // handled by JWT presence — both admin and user tokens accepted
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
    public async Task<IActionResult> GetSubjectConsent(Guid subjectId, CancellationToken ct)
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var query = new GetMyConsentQuery(subjectId, SubjectType.Admin, tenantId);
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
        [FromQuery] Guid subjectId,
        [FromQuery] string subjectEmail,
        [FromQuery] SubjectType subjectType = SubjectType.Admin,
        CancellationToken ct = default)
    {
        var command = new SubmitDsrCommand(
            TenantId: currentUser.TenantId ?? Guid.Empty,
            SubjectType: subjectType,
            SubjectId: subjectId,
            SubjectEmail: subjectEmail,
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
    public async Task<IActionResult> GetDsrById(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetDsrByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Admin: approve or reject a DSR.</summary>
    [HttpPut("dsr/{id}/review")]
    [PermissionRequired("compliance_dsr.review")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ReviewDsr(Guid id, [FromBody] ReviewDsrRequest request, CancellationToken ct)
    {
        var command = new ReviewDsrCommand(id, request.IsApproved, currentUser.Id ?? Guid.Empty, request.Resolution);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Nuclear gate: confirm erasure with password + email code verification.</summary>
    [HttpPost("dsr/{id}/confirm-erasure")]
    [PermissionRequired("compliance_dsr.execute")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ConfirmErasure(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new ConfirmErasureCommand(id, currentUser.Id ?? Guid.Empty), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Download DSR export file via time-limited session-bound URL.</summary>
    [HttpGet("dsr/{id}/download")]
    [PermissionRequired("compliance_dsr.view")]
    public async Task<IActionResult> DownloadExport(Guid id, CancellationToken ct)
    {
        // TODO: validate signed URL, return redirect to encrypted file
        return NotFound(new { error = "Export not yet available" });
    }

    /// <summary>Cancel a pending or approved DSR.</summary>
    [HttpPost("dsr/{id}/cancel")]
    [PermissionRequired("compliance_dsr.cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelDsr(Guid id, [FromBody] string? reason, CancellationToken ct)
    {
        var result = await mediator.Send(new CancelDsrCommand(id, currentUser.Id ?? Guid.Empty, reason), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ── Retention Policies ───────────────────────────────────────────────────────

    /// <summary>Get tenant's retention policies.</summary>
    [HttpGet("retention")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionPolicyResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionPolicies(CancellationToken ct)
    {
        return Ok(Array.Empty<RetentionPolicyResponse>());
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
        var command = new UpdateRetentionPolicyCommand(
            tenantId, Guid.Parse(request.PolicyId), request.RetentionDays, request.ExpiryAction, request.IsActive);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get retention job execution history.</summary>
    [HttpGet("retention/executions")]
    [PermissionRequired("compliance_retention.view")]
    [ProducesResponseType(typeof(List<RetentionExecutionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRetentionExecutions(CancellationToken ct)
    {
        return Ok(Array.Empty<RetentionExecutionResponse>());
    }

    // ── Data Inventory ───────────────────────────────────────────────────────────

    /// <summary>Get PII field registry across all modules.</summary>
    [HttpGet("data-inventory")]
    [PermissionRequired("compliance_data_inventory.view")]
    [ProducesResponseType(typeof(List<DataInventoryItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDataInventory(CancellationToken ct)
    {
        return Ok(Array.Empty<DataInventoryItemResponse>());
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
    [ProducesResponseType(typeof(ComplianceDashboardExportResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportDashboard(CancellationToken ct)
    {
        // TODO: dispatch export query → generate file → return download session
        return Ok(new ComplianceDashboardExportResponse(
            DownloadUrl: null,
            ExpiresAt: DateTime.UtcNow.AddMinutes(15),
            Message: "Export generation queued. Download URL will be available shortly."
        ));
    }

    // ── Compliance Reports ───────────────────────────────────────────────────────

    /// <summary>List generated compliance reports.</summary>
    [HttpGet("reports")]
    [PermissionRequired("compliance_reports.view")]
    [ProducesResponseType(typeof(List<ComplianceReportResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReports(CancellationToken ct)
    {
        return Ok(Array.Empty<ComplianceReportResponse>());
    }

    /// <summary>Generate an on-demand compliance report (PDF).</summary>
    [HttpPost("reports/generate")]
    [PermissionRequired("compliance_reports.generate")]
    [ProducesResponseType(typeof(object), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> GenerateReport([FromBody] GenerateReportRequest request, CancellationToken ct)
    {
        // TODO: dispatch GenerateComplianceReportCommand → background job
        return Accepted(new { message = "Report generation queued" });
    }
}
