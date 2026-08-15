using Entitlements.Application.Queries.Subscriptions.GetMyTenantSubscription;
using API.Extensions;
using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;

using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Self-service subscription endpoints for the current tenant.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[BelongsToModule("Entitlements")]
[Authorize]
[EnableRateLimiting("per-user")]
public class MyTenantSubscriptionController : ControllerBase
{
    private readonly ISender _mediator;

    public MyTenantSubscriptionController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get the active base subscription for the current user's tenant.
    /// Accessible by any authenticated admin (including tenant admins) — no AdminOnly gate.
    /// Returns 204 if the tenant has no active subscription.
    /// </summary>
    [HttpGet("subscriptions/my-tenant")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyTenantSubscription(
        CancellationToken ct = default
    )
    {
        var query = new GetMyTenantSubscriptionQuery();
        var result = await _mediator.Send(query, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return result.Value is null ? NoContent() : Ok(result.Value);
    }
}
