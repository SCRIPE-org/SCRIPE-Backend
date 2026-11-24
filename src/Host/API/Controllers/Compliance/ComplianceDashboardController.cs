using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dashboard;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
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
[AdminOnly]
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
            && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);
        var tenantId = isPlatformCaller
            ? (Guid?)null
            : currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty;
        var result = await mediator.Send(new GetComplianceDashboardQuery(tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Export a compliance dashboard summary (CSV/XLSX).</summary>
    [HttpGet("export")]
    [PermissionRequired("compliance_dashboard.export")]
    [ProducesResponseType(StatusCodes.Status501NotImplemented)]
    public Task<IActionResult> ExportDashboard(CancellationToken ct)
    {
        // Dashboard export is a future feature — background PDF generation
        return Task.FromResult<IActionResult>(
            StatusCode(
                StatusCodes.Status501NotImplemented,
                new ErrorResponse(
                    StatusCodes.Status501NotImplemented,
                    "NOT_IMPLEMENTED",
                    "Dashboard export is not yet available. This feature is planned for a future release."
                )
            )
        );
    }
}
