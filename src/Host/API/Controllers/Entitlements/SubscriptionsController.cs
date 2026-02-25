using Asp.Versioning;
using Core.Application.Authorization;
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
/// Subscription management endpoints — assign and manage edition subscriptions for tenants.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class SubscriptionsController : ControllerBase
{
    private readonly IMediator _mediator;

    public SubscriptionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Assign an edition to a tenant (creates a base subscription).</summary>
    [HttpPost("tenants/{tenantId}/subscription")]
    [PermissionRequired("editions.assign")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignEdition(
        string tenantId,
        [FromBody] AssignEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new AssignEditionCommand(
            tenantId,
            request.EditionId,
            request.Type,
            request.EndDate
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                Core.Application.Common.ErrorType.NotFound => NotFound(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return Created($"/api/v1/subscriptions/{result.Value}", new { id = result.Value });
    }

    /// <summary>Change a tenant's base edition.</summary>
    [HttpPut("tenants/{tenantId}/subscription")]
    [PermissionRequired("editions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangeEdition(
        string tenantId,
        [FromBody] ChangeEditionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ChangeEditionCommand(tenantId, request.EditionId);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                Core.Application.Common.ErrorType.Conflict => Conflict(
                    new { error = result.Error.Message }
                ),
                Core.Application.Common.ErrorType.NotFound => NotFound(
                    new { error = result.Error.Message }
                ),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>Revoke (cancel) a subscription.</summary>
    [HttpDelete("subscriptions/{id}")]
    [PermissionRequired("editions.assign")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSubscription(string id, CancellationToken ct = default)
    {
        var command = new RevokeSubscriptionCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Get all subscriptions for a tenant (including history).</summary>
    [HttpGet("tenants/{tenantId}/subscriptions")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(List<SubscriptionListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantSubscriptions(
        string tenantId,
        CancellationToken ct = default
    )
    {
        var query = new GetTenantSubscriptionsQuery(tenantId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Get a specific subscription by ID.</summary>
    [HttpGet("subscriptions/{id}")]
    [PermissionRequired("editions.view")]
    [ProducesResponseType(typeof(SubscriptionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSubscription(string id, CancellationToken ct = default)
    {
        var query = new GetSubscriptionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }
}
