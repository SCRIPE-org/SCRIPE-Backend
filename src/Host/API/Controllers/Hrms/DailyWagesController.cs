using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Hrms.Application.Commands.DailyWages;
using Hrms.Application.DTOs;
using Hrms.Application.Queries.DailyWages;
using Hrms.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/daily-wages")]
[BelongsToModule("Hrms")]
[API.Filters.Resource("daily-wages")]
[Authorize]
[EnableRateLimiting("per-user")]
public class DailyWagesController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired("daily-wages.view")]
    public async Task<IActionResult> List(
        [FromQuery] string? staffMemberId = null,
        [FromQuery] string? projectId = null,
        [FromQuery] string? constructionSiteId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        [FromQuery] DailyWageEntryStatus? status = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetDailyWageEntriesQuery(
                staffMemberId,
                projectId,
                constructionSiteId,
                startDate,
                endDate,
                status
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("summary")]
    [PermissionRequired("daily-wages.view")]
    public async Task<IActionResult> Summary(
        [FromQuery] string? projectId = null,
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetDailyWageSummaryQuery(projectId, startDate, endDate),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("daily-wages.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateDailyWageEntryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new CreateDailyWageEntryCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/submit")]
    [PermissionRequired("daily-wages.create")]
    public async Task<IActionResult> Submit(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new SubmitDailyWageEntryCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/approve")]
    [PermissionRequired("daily-wages.approve")]
    public async Task<IActionResult> Approve(string id, CancellationToken ct = default)
    {
        var result = await mediator.Send(new ApproveDailyWageEntryCommand(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/reject")]
    [PermissionRequired("daily-wages.approve")]
    public async Task<IActionResult> Reject(
        string id,
        [FromBody] RejectDailyWageEntryRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new RejectDailyWageEntryCommand(id, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("muster/crew")]
    [PermissionRequired("daily-wages.muster")]
    public async Task<IActionResult> GetMusterCrew(
        [FromQuery] string projectId,
        [FromQuery] string constructionSiteId,
        [FromQuery] DateOnly workDate,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(
            new GetForemanMusterCrewQuery(projectId, constructionSiteId, workDate),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("muster")]
    [PermissionRequired("daily-wages.muster")]
    public async Task<IActionResult> SubmitMuster(
        [FromBody] SubmitForemanMusterRequest request,
        CancellationToken ct = default
    )
    {
        var result = await mediator.Send(new SubmitForemanMusterCommand(request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
