using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionLedgers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// User-only controller for viewing the raw post-billing commission ledger entries.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/commission-ledger")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("commissions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class CommissionLedgerController : ControllerBase
{
    private readonly ISender _mediator;

    public CommissionLedgerController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of commission ledger entries.
    /// User only.
    /// </summary>
    [HttpGet]
    [PermissionRequired("commissions.view")]
    [ProducesResponseType(typeof(PagedResult<CommissionLedgerResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLedgers(
        [FromQuery] string? tenantId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] PaymentGatewayType? gateway = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        page = Math.Max(page, 1);

        if (fromDate.HasValue && toDate.HasValue && (toDate.Value - fromDate.Value).TotalDays > 366)
            return this.BadRequestError("Date range must not exceed 1 year.");

        var result = await _mediator.Send(
            new GetCommissionLedgersQuery(
                tenantId,
                page,
                pageSize,
                status,
                gateway,
                fromDate,
                toDate
            ),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
