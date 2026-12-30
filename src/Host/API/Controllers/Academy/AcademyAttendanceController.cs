using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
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
[Resource("academy-attendance")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyAttendanceController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    [HttpGet]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionsPageWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] ApiTrainingSessionFilter filter,
        CancellationToken ct
    )
    {
        if (
            !AcademyWireMapping.TryBindSessionFilter(
                idEncryption,
                filter,
                out var bound,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var result = await mediator.Send(new ListAttendanceSessionsQuery(bound), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSessionsPage(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{sessionId}")]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(typeof(AttendanceRegisterWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sessionId,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(new GetAttendanceRegisterQuery(sessionId), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapAttendanceRegister(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{sessionId}/bulk")]
    [PermissionRequired(AttendanceAccessPolicy.Record)]
    [ProducesResponseType(typeof(BulkAttendanceWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Record(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sessionId,
        [FromBody] BulkAttendanceWireRequest request,
        CancellationToken ct
    )
    {
        List<AttendanceEntry?>? entries = null;
        if (request.Entries != null)
        {
            entries = new List<AttendanceEntry?>(request.Entries.Count);
            foreach (var entry in request.Entries)
            {
                if (entry == null)
                {
                    entries.Add(null);
                    continue;
                }

                if (
                    !AcademyWireMapping.TryDecryptRequired(
                        idEncryption,
                        entry.AthleteId,
                        nameof(entry.AthleteId),
                        out var athleteId,
                        out var err
                    )
                )
                {
                    return this.ErrorResult(err!);
                }

                entries.Add(new AttendanceEntry(athleteId, entry.Status, entry.Reason));
            }
        }

        var commandRequest = new BulkAttendanceRequest(request.ExpectedSessionVersion, entries);
        var result = await mediator.Send(
            new RecordSessionAttendanceCommand(sessionId, commandRequest),
            ct
        );
        return result.IsSuccess
            ? Ok(
                new BulkAttendanceWireResponse(
                    result
                        .Value.Records.Select(r =>
                            AcademyWireMapping.MapAttendanceRecord(idEncryption, r)
                        )
                        .ToList()
                )
            )
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{sessionId}/athletes/{athleteId}/history")]
    [PermissionRequired(AttendanceAccessPolicy.View)]
    [ProducesResponseType(
        typeof(IReadOnlyList<AttendanceHistoryEntryWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> History(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sessionId,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid athleteId,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(new GetAttendanceHistoryQuery(sessionId, athleteId), ct);
        return result.IsSuccess
            ? Ok(
                result
                    .Value.Select(h =>
                        AcademyWireMapping.MapAttendanceHistoryEntry(idEncryption, h)
                    )
                    .ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{sessionId}/athletes/{athleteId}")]
    [PermissionRequired(AttendanceAccessPolicy.Override)]
    [ProducesResponseType(typeof(AttendanceRecordWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Correct(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid sessionId,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid athleteId,
        [FromBody] CorrectAttendanceRequest request,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(
            new CorrectSessionAttendanceCommand(sessionId, athleteId, request),
            ct
        );
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapAttendanceRecord(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }
}

public sealed record AttendanceEntryWireRequest(string AthleteId, string? Status, string? Reason);

public sealed record BulkAttendanceWireRequest(
    string? ExpectedSessionVersion,
    IReadOnlyList<AttendanceEntryWireRequest?>? Entries
);
