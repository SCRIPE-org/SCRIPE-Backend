using Academy.Application.Commands;
using Academy.Application.Queries;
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
[Route("api/v{version:apiVersion}/academy/groups")]
[BelongsToModule("Academy")]
[Resource("academy-groups")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyGroupsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyGroupsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<TrainingGroupWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetGroups(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? offeringId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        [FromQuery] TrainingGroupStatus? status = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetTrainingGroupsQuery(offeringId, branchId, status),
            ct
        );
        return result.IsSuccess
            ? Ok(result.Value.Select(g => AcademyWireMapping.MapGroup(_idEncryption, g)).ToList())
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(typeof(TrainingGroupWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroupById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetTrainingGroupByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapGroup(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-groups.create")]
    [ProducesResponseType(typeof(TrainingGroupWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateGroup(
        [FromBody] CreateTrainingGroupRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.OfferingId,
                nameof(request.OfferingId),
                out var offeringId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new CreateTrainingGroupCommand(
            offeringId,
            request.NameEn,
            request.NameAr,
            request.Code,
            request.MaxCapacity,
            request.MinCapacity,
            request.ScheduleDescriptionEn,
            request.ScheduleDescriptionAr,
            request.ScheduleDaysOfWeek,
            request.ScheduleStartTime,
            request.ScheduleEndTime,
            request.ScheduleTimeZoneId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapGroup(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(TrainingGroupWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateGroup(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateTrainingGroupRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateTrainingGroupCommand(
            id,
            request.NameEn,
            request.NameAr,
            request.Code,
            request.MinCapacity,
            request.MaxCapacity,
            request.Status,
            request.ScheduleDescriptionEn,
            request.ScheduleDescriptionAr,
            request.ScheduleDaysOfWeek,
            request.ScheduleStartTime,
            request.ScheduleEndTime,
            request.ScheduleTimeZoneId,
            request.ExpectedVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapGroup(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("academy-groups.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveGroup(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new ArchiveTrainingGroupCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}/roster")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<GroupRosterItemWireResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoster(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromQuery] bool activeOnly = true,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetGroupRosterQuery(id, activeOnly), ct);
        return result.IsSuccess
            ? Ok(
                result
                    .Value.Select(r => AcademyWireMapping.MapRosterItem(_idEncryption, r))
                    .ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpGet("available-coaches")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<AvailableCoachWireResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetAvailableCoaches(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? sportId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetAvailableCoachesQuery(sportId, branchId), ct);
        return result.IsSuccess
            ? Ok(
                result
                    .Value.Select(c => AcademyWireMapping.MapAvailableCoach(_idEncryption, c))
                    .ToList()
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/memberships")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(GroupMembershipWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignAthlete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] AssignAthleteToGroupRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.EnrollmentId,
                nameof(request.EnrollmentId),
                out var enrollmentId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new AssignAthleteToGroupCommand(
            id,
            enrollmentId,
            request.StartDate,
            request.AgeOverrideJustification
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapMembership(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}/memberships/{membershipId}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAthlete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid membershipId,
        [FromQuery] string? reason = null,
        CancellationToken ct = default
    )
    {
        var command = new RemoveAthleteFromGroupCommand(id, membershipId, reason);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/memberships/{membershipId}/transfer")]
    [PermissionRequired("academy-enrollments.transfer")]
    [ProducesResponseType(typeof(GroupMembershipWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransferAthlete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid membershipId,
        [FromBody] TransferAthleteGroupRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.TargetGroupId,
                nameof(request.TargetGroupId),
                out var targetGroupId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new TransferAthleteGroupCommand(
            membershipId,
            targetGroupId,
            request.Reason,
            request.EffectiveDate,
            request.AgeOverrideJustification
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapMembership(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/coaches")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(GroupCoachWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignCoach(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] AssignGroupCoachRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.StaffMemberId,
                nameof(request.StaffMemberId),
                out var staffMemberId,
                out var err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new AssignGroupCoachCommand(
            id,
            staffMemberId,
            request.Role,
            request.AssignedDate
        );
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapGroupCoach(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id}/coaches/{coachId}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveCoach(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid coachId,
        CancellationToken ct = default
    )
    {
        var command = new RemoveGroupCoachCommand(id, coachId);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}

public sealed record CreateTrainingGroupRequest(
    string OfferingId,
    string NameEn,
    string NameAr,
    string? Code,
    int MaxCapacity,
    int MinCapacity = 1,
    string? ScheduleDescriptionEn = null,
    string? ScheduleDescriptionAr = null,
    IReadOnlyList<int>? ScheduleDaysOfWeek = null,
    string? ScheduleStartTime = null,
    string? ScheduleEndTime = null,
    string? ScheduleTimeZoneId = null
);

public sealed record UpdateTrainingGroupRequest(
    string NameEn,
    string NameAr,
    string? Code,
    int MinCapacity,
    int MaxCapacity,
    TrainingGroupStatus Status,
    string? ScheduleDescriptionEn = null,
    string? ScheduleDescriptionAr = null,
    IReadOnlyList<int>? ScheduleDaysOfWeek = null,
    string? ScheduleStartTime = null,
    string? ScheduleEndTime = null,
    string? ScheduleTimeZoneId = null,
    string? ExpectedVersion = null
);

public sealed record AssignAthleteToGroupRequest(
    string EnrollmentId,
    DateOnly? StartDate = null,
    string? AgeOverrideJustification = null
);

public sealed record TransferAthleteGroupRequest(
    string TargetGroupId,
    string Reason,
    DateOnly? EffectiveDate = null,
    string? AgeOverrideJustification = null
);

public sealed record AssignGroupCoachRequest(
    string StaffMemberId,
    GroupCoachRole Role = GroupCoachRole.HeadCoach,
    DateOnly? AssignedDate = null
);
