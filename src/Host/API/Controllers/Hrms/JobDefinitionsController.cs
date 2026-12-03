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
/// Job Definition / Position catalog management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("job-definitions")]
[Authorize]
[EnableRateLimiting("per-user")]
public class JobDefinitionsController : ControllerBase
{
    private readonly ISender _mediator;

    public JobDefinitionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of job positions
    /// </summary>
    [HttpGet]
    [PermissionRequired("job-definitions.view")]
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

        var query = new GetJobDefinitionsQuery(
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
    /// Get job position by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("job-definitions.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetJobDefinitionByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new job position
    /// </summary>
    [HttpPost]
    [PermissionRequired("job-definitions.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateJobDefinitionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateJobDefinitionCommand(
            request.Code,
            request.Title,
            request.Description,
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
    /// Update an existing job position
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("job-definitions.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateJobDefinitionRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateJobDefinitionCommand(
            id,
            request.Code,
            request.Title,
            request.Description,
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
    /// Delete a job position (guarded against active assignments)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("job-definitions.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteJobDefinitionCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
