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
[Route("api/v{version:apiVersion}/employee-advances")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("employee-advances")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EmployeeAdvancesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("employee-advances.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] EmployeeAdvanceStatus? status = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new GetEmployeeAdvancesQuery(staffMemberId, status), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("employee-advances.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateEmployeeAdvanceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CreateEmployeeAdvanceCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/submit")]
    [PermissionRequired("employee-advances.create")]
    public async Task<IActionResult> Submit(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new SubmitEmployeeAdvanceCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/approve")]
    [PermissionRequired("employee-advances.approve")]
    public async Task<IActionResult> Approve(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ApproveEmployeeAdvanceCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/reject")]
    [PermissionRequired("employee-advances.approve")]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] RejectEmployeeAdvanceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new RejectEmployeeAdvanceCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/disburse")]
    [PermissionRequired("employee-advances.approve")]
    public async Task<IActionResult> Disburse(
        string id,
        [FromBody] DisburseEmployeeAdvanceRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new DisburseEmployeeAdvanceCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/cancel")]
    [PermissionRequired("employee-advances.approve")]
    public async Task<IActionResult> Cancel(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new CancelEmployeeAdvanceCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
