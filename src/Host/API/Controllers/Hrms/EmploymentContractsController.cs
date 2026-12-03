using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.DTOs;
using Hrms.Application.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Employment contract management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("employment-contracts")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EmploymentContractsController : ControllerBase
{
    private readonly ISender _mediator;

    public EmploymentContractsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Get all contracts for a specific staff member
    /// </summary>
    [HttpGet("staff/{staffMemberId}")]
    [PermissionRequired("employment-contracts.view")]
    public async Task<IActionResult> GetByStaffMember(
        string staffMemberId,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetEmploymentContractsByStaffMemberQuery(staffMemberId, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get single employment contract by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("employment-contracts.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetEmploymentContractByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get all contracts expiring within N days across the tenant
    /// </summary>
    [HttpGet("expiring")]
    [PermissionRequired("employment-contracts.view")]
    public async Task<IActionResult> GetExpiring(
        [FromQuery] int withinDays = 30,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetExpiringContractsQuery(withinDays, sortBy, sortDirection),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create a new employment contract
    /// </summary>
    [HttpPost]
    [PermissionRequired("employment-contracts.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateEmploymentContractRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new CreateEmploymentContractCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Renew or amend an existing contract, linking history
    /// </summary>
    [HttpPost("renew")]
    [PermissionRequired("employment-contracts.create")]
    public async Task<IActionResult> Renew(
        [FromBody] RenewEmploymentContractRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new RenewEmploymentContractCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update draft contract or non-substantive active contract metadata
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("employment-contracts.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateEmploymentContractDraftRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpdateEmploymentContractDraftCommand(id, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Terminate an employment contract explicitly
    /// </summary>
    [HttpPost("{id}/terminate")]
    [PermissionRequired("employment-contracts.update")]
    public async Task<IActionResult> Terminate(
        string id,
        [FromBody] TerminateEmploymentContractRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new TerminateEmploymentContractCommand(id, request), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
