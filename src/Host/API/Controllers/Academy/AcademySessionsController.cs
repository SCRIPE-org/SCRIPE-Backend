using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
using Academy.Domain.Enums;
using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/sessions")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademySessionsController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired(SessionAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionsPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] TrainingSessionFilter filter, CancellationToken ct)
    {
        var result = await mediator.Send(new ListTrainingSessionsQuery(filter), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired(SessionAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await mediator.Send(new GetTrainingSessionQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("groups/{groupId:guid}/context")]
    [PermissionRequired(SessionAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionGroupContextDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroupContext(Guid groupId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetTrainingSessionGroupContextQuery(groupId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired(SessionAccessPolicy.Create)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] TrainingSessionSchedule schedule, CancellationToken ct)
    {
        var result = await mediator.Send(new CreateTrainingSessionCommand(schedule), ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { version = "1.0", id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reschedule(Guid id, [FromBody] TrainingSessionSchedule schedule, CancellationToken ct)
    {
        var result = await mediator.Send(new RescheduleTrainingSessionCommand(id, schedule), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/start")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> Start(Guid id, [FromBody] TrainingSessionVersion request, CancellationToken ct) =>
        Transition(id, TrainingSessionStatus.InProgress, request.ExpectedVersion, null, ct);

    [HttpPost("{id:guid}/complete")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> Complete(Guid id, [FromBody] TrainingSessionVersion request, CancellationToken ct) =>
        Transition(id, TrainingSessionStatus.Completed, request.ExpectedVersion, null, ct);

    [HttpPost("{id:guid}/cancel")]
    [PermissionRequired(SessionAccessPolicy.Cancel)]
    [ProducesResponseType(typeof(TrainingSessionDto), StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(Guid id, [FromBody] CancelTrainingSessionRequest request, CancellationToken ct) =>
        Transition(id, TrainingSessionStatus.Cancelled, request.ExpectedVersion, request.Reason, ct);

    private async Task<IActionResult> Transition(Guid id, TrainingSessionStatus target, string? version,
        string? reason, CancellationToken ct)
    {
        var result = await mediator.Send(new TransitionTrainingSessionCommand(id, target, version, reason), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record TrainingSessionVersion(string ExpectedVersion);
public sealed record CancelTrainingSessionRequest(string ExpectedVersion, string Reason);
