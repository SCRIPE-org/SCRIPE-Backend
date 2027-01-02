using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.EmployeeOperations;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.EmployeeOperations;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/employee-penalties")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("employee-penalties")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EmployeePenaltiesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("employee-penalties.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] EmployeePenaltyStatus? status = null,
        [FromQuery] int? applyYear = null,
        [FromQuery] int? applyMonth = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetEmployeePenaltiesQuery(staffMemberId, status, applyYear, applyMonth),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("employee-penalties.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateEmployeePenaltyRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CreateEmployeePenaltyCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/approve")]
    [PermissionRequired("employee-penalties.approve")]
    public async Task<IActionResult> Approve(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ApproveEmployeePenaltyCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/reject")]
    [PermissionRequired("employee-penalties.approve")]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] RejectEmployeePenaltyRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new RejectEmployeePenaltyCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/waive")]
    [PermissionRequired("employee-penalties.approve")]
    public async Task<IActionResult> Waive(
        string id,
        [FromBody] RejectEmployeePenaltyRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new WaiveEmployeePenaltyCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
