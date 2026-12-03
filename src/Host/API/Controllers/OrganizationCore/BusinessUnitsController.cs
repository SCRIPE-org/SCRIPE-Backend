using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;

namespace API.Controllers;

/// <summary>
/// BusinessUnit management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[API.Filters.Resource("business-units")]
[Authorize]
[EnableRateLimiting("per-user")]
public class BusinessUnitsController : ControllerBase
{
    private readonly ISender _mediator;

    public BusinessUnitsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of businessUnits
    /// </summary>
    [HttpGet]
    [PermissionRequired("business-units.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetBusinessUnitsQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get businessUnit by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("business-units.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetBusinessUnitByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new businessUnit
    /// </summary>
    [HttpPost]
    [PermissionRequired("business-units.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateBusinessUnitRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateBusinessUnitCommand(
            request.Name,
            request.LegalEntityId,
            request.ParentBusinessUnitId
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = result.Value },
            new { id = result.Value }
        );
    }

    /// <summary>
    /// Update an existing businessUnit
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("business-units.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateBusinessUnitRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateBusinessUnitCommand(
            id,
            request.Name,
            request.LegalEntityId,
            request.ParentBusinessUnitId
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a businessUnit (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("business-units.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteBusinessUnitCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
