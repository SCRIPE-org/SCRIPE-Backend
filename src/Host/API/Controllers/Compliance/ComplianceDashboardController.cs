using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Common;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dashboard;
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
/// Compliance dashboard endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/dashboard")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_dashboard")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class ComplianceDashboardController(ISender mediator, ICurrentUser currentUser)
    : ControllerBase
{
    /// <summary>Get compliance dashboard KPIs.</summary>
    [HttpGet]
    [PermissionRequired("compliance_dashboard.view")]
    [ProducesResponseType(typeof(ComplianceDashboardResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken ct)
    {
        var isPlatformCaller =
            !currentUser.ClaimTenantId.HasValue
            && !currentUser.EffectiveTenantId.HasValue
            && !currentUser.IsMembershipContext
            && (currentUser.IsSystemProtectedUser || currentUser.IsSuperUser);
        var tenantId = isPlatformCaller
            ? (Guid?)null
            : currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetComplianceDashboardQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Export a compliance dashboard summary (CSV, XLSX, PDF, JSON).</summary>
    [HttpGet("export")]
    [PermissionRequired("compliance_dashboard.export")]
    [EnableRateLimiting("export-heavy")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportDashboard(
        [FromQuery] string format = "csv",
        [FromQuery] string locale = "en",
        CancellationToken ct = default
    )
    {
        var isPlatformCaller = ComplianceTenantScopeHelper.IsPlatformCaller(currentUser);
        var tenantId = isPlatformCaller
            ? (Guid?)null
            : currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty;

        var result = await mediator.Send(
            new ExportComplianceDashboardQuery(tenantId, format, locale),
            ct
        );
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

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
}
