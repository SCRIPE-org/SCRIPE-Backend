
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

/// <summary>
/// Manages financial operations for the Marketplace module.
///
/// Endpoints:
///   GET  /marketplace/financials/purchases               — paginated purchase history (admin)
///   POST /marketplace/financials/purchases               — record a new app purchase
///   GET  /marketplace/financials/payouts                 — paginated payout history for a developer
///   POST /marketplace/financials/payouts/{id}/process    — trigger payout transfer (platform admin)
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/financials")]
[Authorize]
[BelongsToModule("Marketplace")]
[EnableRateLimiting("per-user")]
public class AppFinancialsController(ISender mediator) : ControllerBase
{
    /// <summary>
    /// Returns a paginated list of all app purchases, optionally filtered by tenant.
    /// Platform admin only — requires "apppurchases.view".
    /// </summary>
    [HttpGet("purchases")]
    [PermissionRequired("apppurchases.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPurchases(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] Guid? tenantId = null,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetAppPurchasesQuery(page, Math.Min(pageSize, 100), tenantId), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Records a new app purchase for a tenant.
    /// Requires "apppurchases.create" permission.
    /// Validates the listing is published and prevents duplicate purchases.
    /// </summary>
    [HttpPost("purchases")]
    [PermissionRequired("apppurchases.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Purchase([FromBody] CreateAppPurchaseRequest request, CancellationToken ct)
    {
        var command = new PurchaseAppCommand(request.AppListingId, request.TenantId);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/financials/purchases/{result.Value}", new { id = result.Value });
    }

    /// <summary>
    /// Returns a paginated list of payouts for a specific developer profile.
    /// Requires "developerpayouts.view" permission.
    /// </summary>
    [HttpGet("payouts")]
    [PermissionRequired("developerpayouts.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPayouts(
        [FromQuery] Guid developerProfileId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await mediator.Send(
            new GetDeveloperPayoutsQuery(developerProfileId, page, Math.Min(pageSize, 100)), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Processes a pending payout transfer to a developer.
    /// Transitions: Pending → Processing → Paid.
    /// Requires "developerpayouts.process" permission (platform admin only).
    /// </summary>
    [HttpPost("payouts/{id:guid}/process")]
    [PermissionRequired("developerpayouts.process")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ProcessPayout(Guid id, [FromBody] ProcessPayoutRequest request, CancellationToken ct)
    {
        var command = new ProcessPayoutCommand(id, request.ExternalReference);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return result.Error.Code == "NotFound"
            ? NotFound(new { error = result.Error.Message })
            : BadRequest(new { error = result.Error.Message });
        return NoContent();
    }
}
