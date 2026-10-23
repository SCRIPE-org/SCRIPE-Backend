using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkOrder.Application.Commands;
using WorkOrder.Application.DTOs;
using WorkOrder.Application.Queries;

namespace API.Controllers;

/// <summary>
/// WorkOrderLine management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("WorkOrder")]
[Authorize]
[EnableRateLimiting("per-user")]
public class WorkOrderLinesController : ControllerBase
{
    private readonly ISender _mediator;

    public WorkOrderLinesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of workOrderLines
    /// </summary>
    [HttpGet]
    [PermissionRequired("work-order-lines.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetWorkOrderLinesQuery(page, pageSize, search);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>
    /// Get workOrderLine by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("work-order-lines.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetWorkOrderLineByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : NotFound(new { error = result.Error.Message });
    }

    /// <summary>
    /// Create a new workOrderLine
    /// </summary>
    [HttpPost]
    [PermissionRequired("work-order-lines.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateWorkOrderLineRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateWorkOrderLineCommand(request.TenantId, request.Name);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value }, result.Value);
    }

    /// <summary>
    /// Update an existing workOrderLine
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("work-order-lines.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateWorkOrderLineRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateWorkOrderLineCommand(id, request.TenantId, request.Name);
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return result.Error.Type switch
            {
                ErrorType.NotFound => NotFound(new { error = result.Error.Message }),
                ErrorType.Conflict => Conflict(new { error = result.Error.Message }),
                _ => BadRequest(new { error = result.Error.Message }),
            };
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a workOrderLine (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("work-order-lines.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteWorkOrderLineCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : NotFound(new { error = result.Error.Message });
    }
}
