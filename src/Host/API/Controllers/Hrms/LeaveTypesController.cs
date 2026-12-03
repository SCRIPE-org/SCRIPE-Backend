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
/// Leave Types management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("leave-types")]
[Authorize]
[EnableRateLimiting("per-user")]
public class LeaveTypesController : ControllerBase
{
    private readonly ISender _mediator;

    public LeaveTypesController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all leave types (optionally filtered by active status)
    /// </summary>
    [HttpGet]
    [PermissionRequired("leave-types.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetLeaveTypesQuery(isActive, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get leave type by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("leave-types.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetLeaveTypeByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new leave type
    /// </summary>
    [HttpPost]
    [PermissionRequired("leave-types.manage")]
    public async Task<IActionResult> Create(
        [FromBody] CreateLeaveTypeRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateLeaveTypeCommand(request), ct);
        return result.IsSuccess ? StatusCode(201, result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing leave type
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("leave-types.manage")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateLeaveTypeRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateLeaveTypeCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Seed Egypt standard baseline leave types
    /// </summary>
    [HttpPost("seed-defaults")]
    [PermissionRequired("leave-types.manage")]
    public async Task<IActionResult> SeedDefaults(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new SeedDefaultLeaveTypesCommand(), ct);
        return result.IsSuccess
            ? Ok(new { addedCount = result.Value })
            : this.ErrorResult(result.Error);
    }
}
