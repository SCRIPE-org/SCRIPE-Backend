using Asp.Versioning;
using Compliance.Application.Queries.DataInventory;
using Compliance.Application.DTOs;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Core.Application.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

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

    /// <summary>Create a data inventory item.</summary>
    [HttpPost]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateDataInventoryItem([FromBody] CreateDataInventoryRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.DataInventory.CreateDataInventoryCommand(
            request.ModuleName, request.EntityName, request.FieldName, request.Category,
            request.Sensitivity, request.IsErasable, request.IsExportable, request.LegalBasis);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update a data inventory item.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateDataInventoryItem(Guid id, [FromBody] UpdateDataInventoryRequest request, CancellationToken ct)
    {
        var command = new global::Compliance.Application.Commands.DataInventory.UpdateDataInventoryCommand(
            id, request.ModuleName, request.EntityName, request.FieldName, request.Category,
            request.Sensitivity, request.IsErasable, request.IsExportable, request.LegalBasis);
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Delete a data inventory item.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteDataInventoryItem(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new global::Compliance.Application.Commands.DataInventory.DeleteDataInventoryCommand(id), ct);
        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }
}
