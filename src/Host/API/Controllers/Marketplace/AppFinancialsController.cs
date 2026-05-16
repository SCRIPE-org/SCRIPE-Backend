using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Marketplace.Application.Commands;
using Marketplace.Application.DTOs;
using Marketplace.Application.Queries;

namespace API.Controllers.Marketplace;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/marketplace/financials")]
[Authorize]
[BelongsToModule("Marketplace")]
public class AppFinancialsController(ISender mediator) : ControllerBase
{
    [HttpGet("purchases")]
    [AdminOnly]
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

    [HttpPost("purchases")]
    [AdminOnly]
    [PermissionRequired("apppurchases.view")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Purchase([FromBody] CreateAppPurchaseRequest request, CancellationToken ct)
    {
        var command = new PurchaseAppCommand(request.AppListingId, request.TenantId);
        var result = await mediator.Send(command, ct);
        if (!result.IsSuccess) return BadRequest(new { error = result.Error.Message });
        return Created($"api/v1/marketplace/financials/purchases/{result.Value}", new { id = result.Value });
    }

    [HttpGet("payouts")]
    [AdminOnly]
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
}
