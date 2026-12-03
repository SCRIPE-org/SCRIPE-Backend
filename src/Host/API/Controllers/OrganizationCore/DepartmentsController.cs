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
/// Department management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("OrganizationCore")]
[API.Filters.Resource("departments")]
[Authorize]
[EnableRateLimiting("per-user")]
public class DepartmentsController : ControllerBase
{
    private readonly ISender _mediator;

    public DepartmentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get paginated list of departments
    /// </summary>
    [HttpGet]
    [PermissionRequired("departments.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? branchId = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetDepartmentsQuery(
            page,
            pageSize,
            search,
            branchId,
            isActive,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get department by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("departments.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var query = new GetDepartmentByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new department
    /// </summary>
    [HttpPost]
    [PermissionRequired("departments.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateDepartmentRequest request,
        CancellationToken ct = default
    )
    {
        var effectiveName = !string.IsNullOrWhiteSpace(request.Name)
            ? request.Name
            : (request.NameEn ?? string.Empty);

        var command = new CreateDepartmentCommand(
            effectiveName,
            request.BranchId,
            request.ParentDepartmentId,
            request.Code,
            request.NameEn,
            request.NameAr,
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
    /// Update an existing department
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("departments.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateDepartmentRequest request,
        CancellationToken ct = default
    )
    {
        var effectiveName = !string.IsNullOrWhiteSpace(request.Name)
            ? request.Name
            : (request.NameEn ?? string.Empty);

        var command = new UpdateDepartmentCommand(
            id,
            effectiveName,
            request.BranchId,
            request.ParentDepartmentId,
            request.Code,
            request.NameEn,
            request.NameAr,
            request.Description,
            request.IsActive
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Activate or deactivate a department
    /// </summary>
    [HttpPatch("{id}/status")]
    [PermissionRequired("departments.update")]
    public async Task<IActionResult> UpdateStatus(
        string id,
        [FromBody] UpdateDepartmentStatusRequest request,
        CancellationToken ct = default
    )
    {
        var command = new SetDepartmentStatusCommand(id, request.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a department (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("departments.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var command = new DeleteDepartmentCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
