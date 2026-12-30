using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.DataInventory;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Compliance Data Inventory endpoints — GDPR Article 30 Records of Processing Activities (RoPA).
/// Tenant-scoped: each tenant manages their own processing activities register.
/// Only accessible to operational users.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compliance/data-inventory")]
[BelongsToModule("Compliance")]
[API.Filters.Resource("compliance_data_inventory")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class ComplianceDataInventoryController(
    ISender mediator,
    ICurrentUser currentUser,
    IIdEncryptionService idEnc
) : ControllerBase
{
    /// <summary>
    /// Get PII field registry for the current tenant (GDPR Art. 30 RoPA).
    /// Platform-global entries (seeded at startup) are included as reference data.
    /// </summary>
    [HttpGet]
    [PermissionRequired("compliance_data_inventory.view")]
    [ProducesResponseType(typeof(List<DataInventoryItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDataInventory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var tenantId = currentUser.TenantId;
        var result = await mediator.Send(
            new GetDataInventoryQuery(tenantId, page, pageSize, search),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new data processing activity record for this tenant's RoPA.
    /// </summary>
    [HttpPost]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(typeof(string), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateDataInventoryItem(
        [FromBody] CreateDataInventoryRequest request,
        CancellationToken ct
    )
    {
        var tenantId = currentUser.TenantId ?? Guid.Empty;
        var command = new CreateDataInventoryCommand(
            tenantId,
            request.ModuleName,
            request.EntityName,
            request.FieldName,
            request.DataCategory,
            request.Description,
            request.IsErasable,
            request.IsExportable,
            request.LegalBasis
        );
        var result = await mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetDataInventory), null, idEnc.Encrypt(result.Value))
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update a data processing activity record by encrypted ID.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateDataInventoryItem(
        string id,
        [FromBody] UpdateDataInventoryRequest request,
        CancellationToken ct
    )
    {
        var itemId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (itemId == Guid.Empty)
            return this.BadRequestError("Invalid item ID format.");
        var command = new UpdateDataInventoryCommand(
            itemId,
            request.ModuleName,
            request.EntityName,
            request.FieldName,
            request.DataCategory,
            request.Description,
            request.IsErasable,
            request.IsExportable,
            request.LegalBasis
        )
        {
            DescriptionOmitted = !request.DescriptionSpecified,
        };
        var result = await mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Delete a data processing activity record by encrypted ID.</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("compliance_data_inventory.manage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteDataInventoryItem(string id, CancellationToken ct)
    {
        var itemId = idEnc.TryDecrypt(id) ?? Guid.Empty;
        if (itemId == Guid.Empty)
            return this.BadRequestError("Invalid item ID format.");
        var result = await mediator.Send(new DeleteDataInventoryCommand(itemId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
