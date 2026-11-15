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
[Route("api/v{version:apiVersion}/academy/trials")]
[BelongsToModule("Academy")]
[Authorize]
[EnableRateLimiting("per-user")]
public sealed class AcademyTrialsController : ControllerBase
{
    private readonly ISender _mediator;

    public AcademyTrialsController(ISender mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [PermissionRequired("academy-trials.view")]
    [ProducesResponseType(typeof(IReadOnlyList<TrialDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrials(
        [FromQuery] Guid? offeringId = null,
        [FromQuery] Guid? athleteId = null,
        [FromQuery] string? status = null,
        [FromQuery] Guid? branchId = null,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTrialsQuery(offeringId, athleteId, status, branchId), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpGet("{id:guid}")]
    [PermissionRequired("academy-trials.view")]
    [ProducesResponseType(typeof(TrialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTrialById(Guid id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetTrialByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-trials.create")]
    [ProducesResponseType(typeof(TrialDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestTrial([FromBody] RequestTrialRequest request, CancellationToken ct = default)
    {
        var command = new RequestTrialCommand(
            request.AthleteId,
            request.OfferingId,
            request.ScheduledDate,
            request.ScheduledTime
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/evaluation")]
    [PermissionRequired("academy-trials.review")]
    [ProducesResponseType(typeof(TrialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitEvaluation(
        Guid id,
        [FromBody] SubmitEvaluationRequest request,
        CancellationToken ct = default)
    {
        var command = new SubmitTrialEvaluationCommand(
            id,
            request.TechnicalRecommendation,
            request.RecommendedLevel,
            request.TechnicalScore,
            request.TechnicalNotes,
            request.RubricScores
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    [HttpPost("{id:guid}/decision")]
    [PermissionRequired("academy-trials.update")]
    [ProducesResponseType(typeof(TrialDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DecideTrial(
        Guid id,
        [FromBody] DecideTrialRequest request,
        CancellationToken ct = default)
    {
        var command = new DecideTrialCommand(
            id,
            request.Approved,
            request.Waitlisted,
            request.AdminDecisionNotes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record RequestTrialRequest(
    Guid AthleteId,
    Guid OfferingId,
    DateOnly ScheduledDate,
    string? ScheduledTime
);

public sealed record SubmitEvaluationRequest(
    string TechnicalRecommendation,
    ProgramLevel? RecommendedLevel,
    int? TechnicalScore,
    string? TechnicalNotes,
    IReadOnlyList<RubricCriterionScoreDto>? RubricScores = null
);

public sealed record DecideTrialRequest(
    bool Approved,
    bool Waitlisted,
    string? AdminDecisionNotes
);
