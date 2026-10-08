using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;
using Entitlements.Application.Queries.Commissions.GetAllCommissions;
using Entitlements.Application.Queries.Commissions.GetCommissionDashboard;
using Entitlements.Application.Queries.Commissions.GetCommissionTrends;
using Entitlements.Application.Queries.Commissions.GetTenantCommissions;
using Entitlements.Application.Queries.Commissions.GetTopTenants;
using Entitlements.Application.Queries.Connect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Commission dashboard endpoints for platform administrators.
/// Provides analytics, trends, and reporting for Stripe Connect revenue sharing.
///
/// SECURITY COMPLIANCE:
/// - OWASP A01: [AdminOnly] + [PermissionRequired] â€” no unauthorized access
/// - OWASP A04: Pagination limits, date range guards, top-N caps
/// - ASVS V4.1: Authorization on every endpoint
/// - ASVS V13.1: RESTful pagination enforcement
/// - PCI DSS Req 7.1: Least privilege â€” commissions.view required
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/commissions")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class CommissionsController : ControllerBase
{
    private readonly ISender _mediator;

    public CommissionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get platform-wide commission dashboard.</summary>
    [HttpGet("dashboard")]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(CommissionDashboardResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCommissionDashboardQuery(), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get all commissions (platform admin view).</summary>
    [HttpGet]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(PagedResult<CommissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllCommissions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        // ASVS V13.1.3: Pagination and date range guards
        page = Math.Max(page, 1);
        pageSize = Math.Min(pageSize, 100);

        // OWASP A04: Prevent unbounded date range queries â€” max 1 year
        if (fromDate.HasValue && toDate.HasValue && (toDate.Value - fromDate.Value).TotalDays > 366)
            return BadRequest(new { error = "Date range must not exceed 1 year." });

        var result = await _mediator.Send(
            new GetAllCommissionsQuery(page, pageSize, status, fromDate, toDate),
            ct
        );
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get commissions for a specific tenant.</summary>
    [HttpGet("tenants/{tenantId}")]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(PagedResult<CommissionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantCommissions(
        string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(page, 1);
        pageSize = Math.Min(pageSize, 100);

        if (fromDate.HasValue && toDate.HasValue && (toDate.Value - fromDate.Value).TotalDays > 366)
            return BadRequest(new { error = "Date range must not exceed 1 year." });

        var result = await _mediator.Send(
            new GetTenantCommissionsQuery(tenantId, page, pageSize, status, fromDate, toDate),
            ct
        );
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get commission trend data for charting.</summary>
    [HttpGet("trends")]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(IReadOnlyList<CommissionTrendPoint>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrends(
        [FromQuery] int days = 30,
        [FromQuery] string? tenantId = null,
        CancellationToken ct = default
    )
    {
        // OWASP A04: Cap trend window â€” prevent unbounded resource consumption
        days = Math.Clamp(days, 1, 365);

        var result = await _mediator.Send(new GetCommissionTrendsQuery(days, tenantId), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>Get top revenue-generating tenants.</summary>
    [HttpGet("top-tenants")]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(IReadOnlyList<TopTenantResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTopTenants(
        [FromQuery] int top = 10,
        [FromQuery] DateTime? fromDate = null,
        CancellationToken ct = default
    )
    {
        // OWASP A04: Cap top-N â€” prevent full table scan
        top = Math.Clamp(top, 1, 50);

        var result = await _mediator.Send(new GetTopTenantsQuery(top, fromDate), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update the platform-wide global commission rate.
    /// This is the default rate applied to all tenants without a per-account override.
    /// Requires commissions.view permission (platform admin only).
    /// Rate is stored in DB (ConnectPlatformSettings singleton) â€” takes effect immediately.
    /// </summary>
    [HttpPut("global-rate")]
    [PermissionRequired("commissions.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateGlobalCommissionRate(
        [FromBody] UpdateGlobalRateRequest request,
        CancellationToken ct = default
    )
    {
        if (request == null)
            return BadRequest(new { error = "Request body is required." });

        var result = await _mediator.Send(new UpdateGlobalCommissionRateCommand(request.Rate), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}

// â”€â”€ Request DTO â”€â”€
/// <summary>
/// Represents the UpdateGlobalRateRequest type.
/// </summary>
public record UpdateGlobalRateRequest(decimal Rate);
