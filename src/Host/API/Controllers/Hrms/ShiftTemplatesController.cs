using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Shift Template management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("shift-templates")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ShiftTemplatesController : ControllerBase
{
    private readonly ISender _mediator;

    public ShiftTemplatesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of shift templates
    /// </summary>
    [HttpGet]
    [PermissionRequired("shift-templates.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var query = new GetShiftTemplatesQuery(
            page,
            pageSize,
            search,
            isActive,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get shift template by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("shift-templates.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetShiftTemplateByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new shift template
    /// </summary>
    [HttpPost]
    [PermissionRequired("shift-templates.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateShiftTemplateRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateShiftTemplateCommand(
            request.Code,
            request.Name,
            request.Description,
            request.StartTime,
            request.EndTime,
            request.BreakMinutes,
            request.GraceLateMinutes,
            request.GraceEarlyDepartureMinutes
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
    /// Update an existing shift template
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("shift-templates.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateShiftTemplateRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateShiftTemplateCommand(
            id,
            request.Name,
            request.Description,
            request.StartTime,
            request.EndTime,
            request.BreakMinutes,
            request.GraceLateMinutes,
            request.GraceEarlyDepartureMinutes,
            request.IsActive
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a shift template (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("shift-templates.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteShiftTemplateCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
