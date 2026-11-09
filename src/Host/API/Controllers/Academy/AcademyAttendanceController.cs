using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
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
[Route("api/v{version:apiVersion}/academy/attendance")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyAttendanceController(ISender mediator) : ControllerBase
{
    [HttpGet]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionsPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] TrainingSessionFilter filter, CancellationToken ct)
    {
        var result = await mediator.Send(new ListAttendanceSessionsQuery(filter), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{sessionId:guid}")]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(typeof(AttendanceRegister), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid sessionId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAttendanceRegisterQuery(sessionId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{sessionId:guid}/bulk")]
    [PermissionRequired(AttendanceAccessPolicy.Record)]
    [ProducesResponseType(typeof(BulkAttendanceResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Record(Guid sessionId, [FromBody] BulkAttendanceRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new RecordSessionAttendanceCommand(sessionId, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{sessionId:guid}/athletes/{athleteId:guid}/history")]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(typeof(IReadOnlyList<AttendanceHistoryEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(Guid sessionId, Guid athleteId, CancellationToken ct)
    {
        var result = await mediator.Send(new GetAttendanceHistoryQuery(sessionId, athleteId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPut("{sessionId:guid}/athletes/{athleteId:guid}")]
    [PermissionRequired(AttendanceAccessPolicy.Override)]
    [ProducesResponseType(typeof(AttendanceRecord), StatusCodes.Status200OK)]
    public async Task<IActionResult> Correct(
        Guid sessionId, Guid athleteId, [FromBody] CorrectAttendanceRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new CorrectSessionAttendanceCommand(sessionId, athleteId, request), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
