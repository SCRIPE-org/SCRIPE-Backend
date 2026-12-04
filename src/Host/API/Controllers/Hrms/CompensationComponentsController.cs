using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Compensation;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Employee compensation components: allowances, bonuses, commissions, and recorded deductions
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/compensation-components")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("compensation-components")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CompensationComponentsController : ControllerBase
{
    private readonly ISender _mediator;

    public CompensationComponentsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all compensation components for a staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("compensation-components.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        [FromQuery] CompensationComponentCategory? category = null,
        [FromQuery] bool activeOnly = false,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetStaffCompensationComponentsQuery(
                staffMemberId,
                category,
                activeOnly,
                sortBy,
                sortDirection
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get active compensation components breakdown summary for a staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}/summary")]
    [PermissionRequired("compensation-components.view")]
    public async Task<IActionResult> GetSummary(
        string staffMemberId,
        [FromQuery] DateOnly? asOfDate = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetCompensationComponentsSummaryQuery(staffMemberId, asOfDate),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new compensation component (allowance, bonus, commission, or recorded deduction)
    /// </summary>
    [HttpPost]
    [PermissionRequired("compensation-components.manage")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCompensationComponentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateCompensationComponentCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing active compensation component
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("compensation-components.manage")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateCompensationComponentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateCompensationComponentCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a future effective-dated revision for an active compensation component
    /// </summary>
    [HttpPost("{id}/revise")]
    [PermissionRequired("compensation-components.manage")]
    public async Task<IActionResult> Revise(
        string id,
        [FromBody] ReviseCompensationComponentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ReviseCompensationComponentCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Explicitly cancel a compensation component with documented reason
    /// </summary>
    [HttpPost("{id}/cancel")]
    [PermissionRequired("compensation-components.manage")]
    public async Task<IActionResult> Cancel(
        string id,
        [FromBody] CancelCompensationComponentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CancelCompensationComponentCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
