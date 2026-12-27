using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.Reports;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Reports;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.DataExchange;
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
[API.Filters.Resource("compliance_reports")]
[Authorize]
[OperationalUserOnly]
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
        // Only platform-scoped super/protected users (not tenant-bound or membership-context callers) may pass null.
        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedUser || currentUser.IsSuperUser);
        var tenantId = isPlatformCaller
            ? (Guid?)null
            : (currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty);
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
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadReport(
        string id,
        [FromQuery] string format = "csv",
        [FromQuery] string locale = "en",
        CancellationToken ct = default
    )
    {
        var reportId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (reportId == Guid.Empty)
            return this.BadRequestError("Invalid report ID format.");

        // If a real local blob URL exists, validate strict local redirect before issuing 302.
        // Skip the static redirect whenever the caller has FLS restrictions on compliance reports
        // so DownloadComplianceReportQuery produces an FLS-redacted export instead.
        var peek = await mediator.Send(new GetComplianceReportByIdQuery(reportId), ct);
        if (!peek.IsSuccess)
            return this.ErrorResult(peek.Error);
        if (!string.IsNullOrEmpty(peek.Value.FileUrl) && !HasComplianceReportFieldRestrictions())
        {
            if (!IsSafeLocalRedirectUrl(peek.Value.FileUrl))
                return this.BadRequestError("Invalid report download URL.");

            return Redirect(peek.Value.FileUrl);
        }

        // All format logic lives in the handler — controller is a pure dispatcher
        var tenantIdEnc = idEnc.Encrypt(
            currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty
        );
        var query = new DownloadComplianceReportQuery(reportId, tenantIdEnc, format, locale);
        var result = await mediator.Send(query, ct);
        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        if (HttpContext?.Items is not null)
        {
            HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced] = true;
        }
        if (Response?.Headers is not null)
        {
            Response.Headers.XContentTypeOptions = "nosniff";
        }
        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    private bool HasComplianceReportFieldRestrictions()
    {
        if (currentUser.IsSystemProtectedUser)
        {
            return false;
        }

        if (
            HttpContext.Items["RestrictedFields"] is HashSet<string> itemRestrictions
            && itemRestrictions.Count > 0
        )
        {
            return true;
        }

        var restricted = currentUser.RestrictedFields;
        if (restricted is null || restricted.Count == 0)
        {
            return false;
        }

        foreach (var kv in restricted)
        {
            if (
                (
                    string.Equals(kv.Key, "compliance_reports", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                        kv.Key,
                        "compliance.reports",
                        StringComparison.OrdinalIgnoreCase
                    )
                ) && kv.Value is { Count: > 0 }
            )
            {
                return true;
            }
        }

        return false;
    }

    private bool IsSafeLocalRedirectUrl(string url) =>
        !string.IsNullOrWhiteSpace(url)
        && url.StartsWith('/')
        && !url.StartsWith("//", StringComparison.Ordinal)
        && !url.StartsWith("/\\", StringComparison.Ordinal)
        && !url.Any(char.IsControl)
        && Url.IsLocalUrl(url);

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
