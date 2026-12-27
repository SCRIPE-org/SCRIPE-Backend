using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Billing.GetPlatformStripeDashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Platform Stripe Dashboard — system users can view their platform Stripe account details,
/// balances, recent transactions, payouts, and Connect account summary.
/// This is a read-only mirror of the platform's Stripe account.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/platform-stripe")]
[BelongsToModule("Entitlements")]
[API.Filters.Resource("platform_stripe")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class PlatformStripeController : ControllerBase
{
    private readonly ISender _mediator;

    public PlatformStripeController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get the complete Platform Stripe Dashboard data.
    /// Returns account info, balance, recent transactions, payouts, Connect summary, and quick links.
    /// </summary>
    [HttpGet("dashboard")]
    [PermissionRequired("platform_stripe.view")]
    [ProducesResponseType(typeof(PlatformStripeDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetDashboard(CancellationToken ct = default)
    {
        var query = new GetPlatformStripeDashboardQuery();
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
