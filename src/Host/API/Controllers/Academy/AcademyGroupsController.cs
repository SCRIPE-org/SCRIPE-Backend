using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using Academy.Application.Commands;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using Academy.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/groups")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyGroupsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyGroupsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(typeof(IReadOnlyList<TrainingGroupDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetGroups(
        [FromQuery] Guid? offeringId = null,
        [FromQuery] Guid? branchId = null,
        [FromQuery] TrainingGroupStatus? status = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTrainingGroupsQuery(offeringId, branchId, status), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(typeof(TrainingGroupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGroupById(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTrainingGroupByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-groups.create")]
    [ProducesResponseType(typeof(TrainingGroupDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateGroup([FromBody] CreateTrainingGroupRequest request, CancellationToken ct = default)
    {
        var command = new CreateTrainingGroupCommand(
            request.OfferingId,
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
            ? CreatedAtAction(nameof(GetGroupById), new { version = "1.0", id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    [HttpPut("{id:guid}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(TrainingGroupDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateGroup(Guid id, [FromBody] UpdateTrainingGroupRequest request, CancellationToken ct = default)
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
            request.ScheduleTimeZoneId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}")]
    [PermissionRequired("academy-groups.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchiveGroup(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new ArchiveTrainingGroupCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}/roster")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(typeof(IReadOnlyList<GroupRosterItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoster(Guid id, [FromQuery] bool activeOnly = true, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetGroupRosterQuery(id, activeOnly), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("available-coaches")]
    [PermissionRequired("academy-groups.view")]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableCoachDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailableCoaches([FromQuery] Guid? sportId = null, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetAvailableCoachesQuery(sportId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/memberships")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(GroupMembershipDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignAthlete(Guid id, [FromBody] AssignAthleteToGroupRequest request, CancellationToken ct = default)
    {
        var command = new AssignAthleteToGroupCommand(id, request.EnrollmentId, request.StartDate, request.AgeOverrideJustification);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}/memberships/{membershipId:guid}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAthlete(Guid id, Guid membershipId, [FromQuery] string? reason = null, CancellationToken ct = default)
    {
        var command = new RemoveAthleteFromGroupCommand(id, membershipId, reason);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/memberships/{membershipId:guid}/transfer")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(GroupMembershipDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransferAthlete(
        Guid id,
        Guid membershipId,
        [FromBody] TransferAthleteGroupRequest request,
        CancellationToken ct = default)
    {
        var command = new TransferAthleteGroupCommand(membershipId, request.TargetGroupId, request.Reason, request.EffectiveDate, request.AgeOverrideJustification);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/coaches")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(typeof(GroupCoachDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignCoach(Guid id, [FromBody] AssignGroupCoachRequest request, CancellationToken ct = default)
    {
        var command = new AssignGroupCoachCommand(id, request.StaffMemberId, request.Role, request.AssignedDate);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpDelete("{id:guid}/coaches/{coachId:guid}")]
    [PermissionRequired("academy-groups.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveCoach(Guid id, Guid coachId, CancellationToken ct = default)
    {
        var command = new RemoveGroupCoachCommand(id, coachId);
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}

public sealed record CreateTrainingGroupRequest(
    Guid OfferingId,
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
    string? ScheduleTimeZoneId = null
);

public sealed record AssignAthleteToGroupRequest(
    Guid EnrollmentId,
    DateOnly? StartDate = null,
    string? AgeOverrideJustification = null
);

public sealed record TransferAthleteGroupRequest(
    Guid TargetGroupId,
    string Reason,
    DateOnly? EffectiveDate = null,
    string? AgeOverrideJustification = null
);

public sealed record AssignGroupCoachRequest(
    Guid StaffMemberId,
    GroupCoachRole Role = GroupCoachRole.HeadCoach,
    DateOnly? AssignedDate = null
);
