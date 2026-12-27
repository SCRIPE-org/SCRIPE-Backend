using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Finance.Application.DTOs;
using Finance.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Authoritative analytical and read-model endpoints for Finance operations.
/// Fails closed if caller lacks required Finance view permissions or requested scope.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/finance/analytics")]
[BelongsToModule("Finance")]
[Authorize]
[OperationalUserOnly]
[PermissionRequired("finance.receivables.view")]
[PermissionRequired("finance.payments.view")]
[EnableRateLimiting("per-user")]
public sealed class FinanceAnalyticsController : ControllerBase
{
    private readonly ISender _mediator;

    public FinanceAnalyticsController(ISender mediator) => _mediator = mediator;

    [HttpGet("summary")]
    [ProducesResponseType(typeof(VenueMoneySummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSummary(
        [FromQuery] DateTime? dateFromUtc,
        [FromQuery] DateTime? dateToUtc,
        [FromQuery] string? currencyCode,
        [FromQuery] string? resourceId,
        [FromQuery] string? facilityResourceProfileId,
        [FromQuery] string? branchId,
        [FromQuery] string? siteId,
        [FromQuery] string? departmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetVenueMoneySummaryQuery(
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("trend")]
    [ProducesResponseType(typeof(VenueMoneyTrendResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetTrend(
        [FromQuery] DateTime? dateFromUtc,
        [FromQuery] DateTime? dateToUtc,
        [FromQuery] string? interval,
        [FromQuery] string? currencyCode,
        [FromQuery] string? resourceId,
        [FromQuery] string? facilityResourceProfileId,
        [FromQuery] string? branchId,
        [FromQuery] string? siteId,
        [FromQuery] string? departmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetVenueMoneyTrendQuery(
                dateFromUtc,
                dateToUtc,
                interval,
                currencyCode,
                resourceId,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("by-resource")]
    [ProducesResponseType(typeof(VenueMoneyResourcePerformanceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetByResource(
        [FromQuery] DateTime? dateFromUtc,
        [FromQuery] DateTime? dateToUtc,
        [FromQuery] string? currencyCode,
        [FromQuery] string? facilityResourceProfileId,
        [FromQuery] string? branchId,
        [FromQuery] string? siteId,
        [FromQuery] string? departmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetVenueMoneyByResourceQuery(
                dateFromUtc,
                dateToUtc,
                currencyCode,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("by-time")]
    [ProducesResponseType(typeof(VenueMoneyTimeOfDayResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetByTime(
        [FromQuery] DateTime? dateFromUtc,
        [FromQuery] DateTime? dateToUtc,
        [FromQuery] string? currencyCode,
        [FromQuery] string? resourceId,
        [FromQuery] string? facilityResourceProfileId,
        [FromQuery] string? branchId,
        [FromQuery] string? siteId,
        [FromQuery] string? departmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetVenueMoneyByTimeOfDayQuery(
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("payment-methods")]
    [ProducesResponseType(typeof(VenueMoneyPaymentMethodsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPaymentMethods(
        [FromQuery] DateTime? dateFromUtc,
        [FromQuery] DateTime? dateToUtc,
        [FromQuery] string? currencyCode,
        [FromQuery] string? resourceId,
        [FromQuery] string? facilityResourceProfileId,
        [FromQuery] string? branchId,
        [FromQuery] string? siteId,
        [FromQuery] string? departmentId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetVenueMoneyPaymentMethodsQuery(
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId,
                facilityResourceProfileId,
                branchId,
                siteId,
                departmentId
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
