using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// User subscription management — assign/change/cancel end-user plans.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/user-subscriptions")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class UserSubscriptionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public UserSubscriptionsController(IMediator mediator) => _mediator = mediator;

    /// <summary>Get all user subscriptions for a tenant.</summary>
    [HttpGet]
    [PermissionRequired("user_subscriptions.view")]
    [ProducesResponseType(typeof(PagedResult<UserSubscriptionListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubscriptions(
        [FromQuery] string tenantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? userId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetUserSubscriptionsQuery(tenantId, page, pageSize, status, userId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a user's active subscription.</summary>
    [HttpGet("active")]
    [PermissionRequired("user_subscriptions.view")]
    [ProducesResponseType(typeof(UserSubscriptionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActiveSubscription(
        [FromQuery] string tenantId,
        [FromQuery] string userId,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new GetUserActiveSubscriptionQuery(tenantId, userId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Assign a user to a plan (admin action).</summary>
    [HttpPost]
    [PermissionRequired("user_subscriptions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<IActionResult> AssignUserToPlan(
        [FromQuery] string tenantId,
        [FromBody] AssignUserPlanRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new AssignUserToPlanCommand(tenantId, request.UserId, request.TenantPlanId), ct);
        return result.IsSuccess
            ? Created($"/api/v1/user-subscriptions/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Change a user's plan.</summary>
    [HttpPut("{id}/change-plan")]
    [PermissionRequired("user_subscriptions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ChangeUserPlan(
        string id,
        [FromBody] ChangeUserPlanRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new ChangeUserPlanCommand(id, request.NewTenantPlanId), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Cancel a user's subscription.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("user_subscriptions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CancelSubscription(
        string id,
        [FromQuery] string? reason = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new CancelUserSubscriptionCommand(id, reason), ct);
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Set a per-user feature override.</summary>
    [HttpPost("overrides")]
    [PermissionRequired("user_subscriptions.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    public async Task<IActionResult> SetOverride(
        [FromQuery] string tenantId,
        [FromBody] SetUserPlanOverrideRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new SetUserPlanOverrideCommand(
                tenantId, request.UserId, request.FeatureKey,
                request.Value, request.Reason, request.ExpiresAt), ct);
        return result.IsSuccess
            ? Created($"/api/v1/user-subscriptions/overrides/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Remove a per-user feature override.</summary>
    [HttpDelete("overrides/{id}")]
    [PermissionRequired("user_subscriptions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RemoveOverride(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new RemoveUserPlanOverrideCommand(id), ct);
        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
