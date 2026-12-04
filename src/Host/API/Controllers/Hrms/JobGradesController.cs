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
/// Job Grade catalog management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("job-grades")]
[Authorize]
[EnableRateLimiting("per-user")]
public class JobGradesController : ControllerBase
{
    private readonly ISender _mediator;

    public JobGradesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of job grades
    /// </summary>
    [HttpGet]
    [PermissionRequired("job-grades.view")]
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

        var query = new GetJobGradesQuery(page, pageSize, search, isActive, sortBy, sortDirection);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get job grade by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("job-grades.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetJobGradeByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new job grade
    /// </summary>
    [HttpPost]
    [PermissionRequired("job-grades.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateJobGradeRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateJobGradeCommand(
            request.Code,
            request.Label,
            request.Description,
            request.SortOrder,
            request.IsActive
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
    /// Update an existing job grade
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("job-grades.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateJobGradeRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateJobGradeCommand(
            id,
            request.Code,
            request.Label,
            request.Description,
            request.SortOrder,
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
    /// Delete a job grade (guarded against active assignments)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("job-grades.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteJobGradeCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
