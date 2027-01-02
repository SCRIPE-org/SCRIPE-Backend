using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.Projects;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.Projects;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/projects")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("hrms-projects")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ProjectsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("hrms-projects.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? search = null,
        [FromQuery] HrmsProjectStatus? status = null,
        [FromQuery] string? branchId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetHrmsProjectsQuery(search, status, branchId, page, pageSize),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("hrms-projects.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new GetHrmsProjectByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("hrms-projects.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateHrmsProjectRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CreateHrmsProjectCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateHrmsProjectRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new UpdateHrmsProjectCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/status")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> ChangeStatus(
        string id,
        [FromBody] ChangeHrmsProjectStatusRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new ChangeHrmsProjectStatusCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("hrms-projects.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new DeleteHrmsProjectCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/assignments")]
    [PermissionRequired("hrms-projects.view")]
    public async Task<IActionResult> ListAssignments(
        string id,
        [FromQuery] string? constructionSiteId = null,
        [FromQuery] bool? activeOnly = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetProjectStaffAssignmentsQuery(id, constructionSiteId, null, activeOnly),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("assignments")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> AssignStaff(
        [FromBody] CreateProjectStaffAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new AssignStaffToProjectCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("assignments/{assignmentId}/end")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> EndAssignment(
        string assignmentId,
        [FromBody] EndProjectStaffAssignmentRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new EndProjectStaffAssignmentCommand(assignmentId, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
