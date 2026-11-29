using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// StaffCompetency management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("staff-competencies")]
[Authorize]
[EnableRateLimiting("per-user")]
public class StaffCompetenciesController : ControllerBase
{
    private readonly ISender _mediator;

    public StaffCompetenciesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of staffCompetencies
    /// </summary>
    [HttpGet]
    [PermissionRequired("staff-competencies.view")]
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

        var query = new GetStaffCompetenciesQuery(page, pageSize, search, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get staffCompetency by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("staff-competencies.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetStaffCompetencyByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new staffCompetency
    /// </summary>
    [HttpPost]
    [PermissionRequired("staff-competencies.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateStaffCompetencyRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateStaffCompetencyCommand(
            request.StaffMemberId,
            request.CompetencyName,
            request.Level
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
    /// Update an existing staffCompetency
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("staff-competencies.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateStaffCompetencyRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateStaffCompetencyCommand(
            id,
            request.StaffMemberId,
            request.CompetencyName,
            request.Level
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a staffCompetency (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("staff-competencies.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteStaffCompetencyCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
