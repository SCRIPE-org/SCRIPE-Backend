using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetCurrentTenantSubscription;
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
public class CurrentTenantSubscriptionController : ControllerBase
{
    private readonly ISender _mediator;

    public CurrentTenantSubscriptionController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get the active base subscription for the current user's tenant.
    /// Accessible by any authenticated user (including tenant users) — no OperationalUserOnly gate.
    /// Returns 204 if the tenant has no active subscription.
    /// </summary>
    [HttpGet("subscriptions/current-tenant")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentTenantSubscription(CancellationToken ct = default)
    {
        var query = new GetCurrentTenantSubscriptionQuery();
        var result = await _mediator.Send(query, ct);

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return result.Value is null ? NoContent() : Ok(result.Value);
    }
}
