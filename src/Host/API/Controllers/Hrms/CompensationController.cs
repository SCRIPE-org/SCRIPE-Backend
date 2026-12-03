using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Compensation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Authoritative employee compensation and remuneration baseline endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("compensation")]
[Authorize]
[EnableRateLimiting("per-user")]
public class CompensationController : ControllerBase
{
    private readonly ISender _mediator;

    public CompensationController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get effective compensation rate and summary for a staff member as of a given date
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("compensation.view")]
    public async Task<IActionResult> GetStaffCompensation(
        string staffMemberId,
        [FromQuery] DateOnly? asOfDate = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetStaffCompensationQuery(staffMemberId, asOfDate),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get full compensation history records for a staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}/history")]
    [PermissionRequired("compensation.view")]
    public async Task<IActionResult> GetCompensationHistory(
        string staffMemberId,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetCompensationHistoryQuery(staffMemberId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Register a new authoritative compensation rate for a staff member
    /// </summary>
    [HttpPost]
    [PermissionRequired("compensation.manage")]
    public async Task<IActionResult> RegisterRate(
        [FromBody] RegisterCompensationRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RegisterCompensationRateCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing compensation record
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("compensation.manage")]
    public async Task<IActionResult> UpdateRate(
        string id,
        [FromBody] UpdateCompensationRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UpdateCompensationRateCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
