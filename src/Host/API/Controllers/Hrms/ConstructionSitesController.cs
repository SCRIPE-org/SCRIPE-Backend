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
[Route("api/v{version:apiVersion}/construction-sites")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("hrms-projects")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ConstructionSitesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("hrms-projects.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? projectId = null,
        [FromQuery] ConstructionSiteStatus? status = null,
        [FromQuery] string? branchId = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetConstructionSitesQuery(projectId, status, branchId, search),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("hrms-projects.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateConstructionSiteRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CreateConstructionSiteCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateConstructionSiteRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new UpdateConstructionSiteCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/status")]
    [PermissionRequired("hrms-projects.update")]
    public async Task<IActionResult> ChangeStatus(
        string id,
        [FromBody] ChangeConstructionSiteStatusRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new ChangeConstructionSiteStatusCommand(id, request),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("hrms-projects.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new DeleteConstructionSiteCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
