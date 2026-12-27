using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Application.Security;
using Academy.Domain.Enums;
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
[Route("api/v{version:apiVersion}/academy/sessions")]
[BelongsToModule("Academy")]
[Resource("academy-sessions")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademySessionsController(ISender mediator, IIdEncryptionService idEncryption)
    : ControllerBase
{
    [HttpGet]
    [PermissionRequired(SessionAccessPolicy.View)]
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

        var result = await mediator.Send(new ListTrainingSessionsQuery(bound), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSessionsPage(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired(SessionAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(new GetTrainingSessionQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSession(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpGet("groups/{groupId}/context")]
    [PermissionRequired(SessionAccessPolicy.View)]
    [ProducesResponseType(typeof(TrainingSessionGroupContextWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroupContext(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid groupId,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(new GetTrainingSessionGroupContextQuery(groupId), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSessionGroupContext(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired(SessionAccessPolicy.Create)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] TrainingSessionScheduleWireRequest request,
        CancellationToken ct
    )
    {
        if (!TryBuildSchedule(request, out var schedule, out var err))
        {
            return this.ErrorResult(err!);
        }

        var result = await mediator.Send(new CreateTrainingSessionCommand(schedule), ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapSession(idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reschedule(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] TrainingSessionScheduleWireRequest request,
        CancellationToken ct
    )
    {
        if (!TryBuildSchedule(request, out var schedule, out var err))
        {
            return this.ErrorResult(err!);
        }

        var result = await mediator.Send(new RescheduleTrainingSessionCommand(id, schedule), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSession(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/start")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Start(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] TrainingSessionVersion request,
        CancellationToken ct
    ) => Transition(id, TrainingSessionStatus.InProgress, request.ExpectedVersion, null, ct);

    [HttpPost("{id}/complete")]
    [PermissionRequired(SessionAccessPolicy.Update)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Complete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] TrainingSessionVersion request,
        CancellationToken ct
    ) => Transition(id, TrainingSessionStatus.Completed, request.ExpectedVersion, null, ct);

    [HttpPost("{id}/cancel")]
    [PermissionRequired(SessionAccessPolicy.Cancel)]
    [ProducesResponseType(typeof(TrainingSessionWireResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] CancelTrainingSessionRequest request,
        CancellationToken ct
    ) =>
        Transition(
            id,
            TrainingSessionStatus.Cancelled,
            request.ExpectedVersion,
            request.Reason,
            ct
        );

    private bool TryBuildSchedule(
        TrainingSessionScheduleWireRequest request,
        out TrainingSessionSchedule schedule,
        out Core.Application.Common.Error? err
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                idEncryption,
                request.GroupId,
                nameof(request.GroupId),
                out var groupId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                idEncryption,
                request.ExternalLocationId,
                nameof(request.ExternalLocationId),
                out var extLocId,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                idEncryption,
                request.VenueReservationId,
                nameof(request.VenueReservationId),
                out var venueResId,
                out err
            )
            || !AcademyWireMapping.TryDecryptList(
                idEncryption,
                request.CoachStaffMemberIds,
                nameof(request.CoachStaffMemberIds),
                out var coachIds,
                out err
            )
            || !AcademyWireMapping.TryDecryptOptional(
                idEncryption,
                request.SubstituteCoachStaffMemberId,
                nameof(request.SubstituteCoachStaffMemberId),
                out var subCoachId,
                out err
            )
        )
        {
            schedule = null!;
            return false;
        }

        schedule = new TrainingSessionSchedule(
            groupId,
            request.StartUtc,
            request.EndUtc,
            request.TimeZoneId,
            request.ObjectivesEn,
            request.ObjectivesAr,
            request.LocationMode,
            extLocId,
            request.PartnerReservationReference,
            venueResId,
            coachIds,
            subCoachId,
            request.ExpectedVersion
        );
        err = null;
        return true;
    }

    private async Task<IActionResult> Transition(
        Guid id,
        TrainingSessionStatus target,
        string? version,
        string? reason,
        CancellationToken ct
    )
    {
        var result = await mediator.Send(
            new TransitionTrainingSessionCommand(id, target, version, reason),
            ct
        );
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapSession(idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }
}

public sealed record TrainingSessionScheduleWireRequest(
    string GroupId,
    DateTime StartUtc,
    DateTime EndUtc,
    string TimeZoneId,
    string? ObjectivesEn,
    string? ObjectivesAr,
    TrainingSessionLocationMode LocationMode,
    string? ExternalLocationId,
    string? PartnerReservationReference,
    string? VenueReservationId,
    IReadOnlyList<string>? CoachStaffMemberIds,
    string? SubstituteCoachStaffMemberId,
    string? ExpectedVersion = null
);

public sealed record TrainingSessionVersion(string ExpectedVersion);

public sealed record CancelTrainingSessionRequest(string ExpectedVersion, string Reason);
