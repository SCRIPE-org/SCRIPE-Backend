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
[Route("api/v{version:apiVersion}/employee-custody")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("employee-custody")]
[Authorize]
[EnableRateLimiting("per-user")]
public class EmployeeCustodyController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("employee-custody.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] string? projectId = null,
        [FromQuery] EmployeeCustodyStatus? status = null,
        [FromQuery] bool? outstandingOnly = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetEmployeeCustodyQuery(staffMemberId, projectId, status, outstandingOnly),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("employee-custody.manage")]
    public async Task<IActionResult> Issue(
        [FromBody] IssueEmployeeCustodyRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new IssueEmployeeCustodyCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/return")]
    [PermissionRequired("employee-custody.manage")]
    public async Task<IActionResult> Return(
        string id,
        [FromBody] ReturnEmployeeCustodyRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ReturnEmployeeCustodyCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
