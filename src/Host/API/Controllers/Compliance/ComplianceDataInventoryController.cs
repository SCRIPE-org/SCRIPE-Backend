using Asp.Versioning;
using Compliance.Application.Queries.DataInventory;
using Compliance.Application.DTOs;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Compliance;

/// <summary>
/// Compliance data inventory endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/data-inventory")]
[BelongsToModule("Compliance")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ComplianceDataInventoryController(IMediator mediator) : ControllerBase
{
    /// <summary>Get PII field registry across all modules.</summary>
    [HttpGet]
    [PermissionRequired("compliance_data_inventory.view")]
    [ProducesResponseType(typeof(List<DataInventoryItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDataInventory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await mediator.Send(new GetDataInventoryQuery(page, pageSize, search), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }
}
