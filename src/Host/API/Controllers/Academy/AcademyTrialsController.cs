using Academy.Application.Commands;
using Academy.Application.DTOs;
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
[Route("api/v{version:apiVersion}/academy/trials")]
[BelongsToModule("Academy")]
[Resource("academy-trials")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public sealed class AcademyTrialsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyTrialsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    [HttpGet("rubric")]
    [PermissionRequired("academy-trials.view")]
    [ProducesResponseType(typeof(TrialRubricDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetActiveRubric(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? sportId = null,
        [FromQuery] string? sportCode = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetActiveTrialRubricQuery(sportId, sportCode), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapTrialRubric(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpGet]
    [PermissionRequired("academy-trials.view")]
    [ProducesResponseType(typeof(IReadOnlyList<TrialWireResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrials(
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? offeringId = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? athleteId = null,
        [FromQuery] string? status = null,
        [FromQuery, ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))]
            Guid? branchId = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new GetTrialsQuery(offeringId, athleteId, status, branchId),
            ct
        );
        return result.IsSuccess
            ? Ok(result.Value.Select(t => AcademyWireMapping.MapTrial(_idEncryption, t)).ToList())
            : this.ErrorResult(result.Error);
    }

    [HttpGet("{id}")]
    [PermissionRequired("academy-trials.view")]
    [ProducesResponseType(typeof(TrialWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTrialById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetTrialByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapTrial(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost]
    [PermissionRequired("academy-trials.create")]
    [ProducesResponseType(typeof(TrialWireResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RequestTrial(
        [FromBody] RequestTrialRequest request,
        CancellationToken ct = default
    )
    {
        if (
            !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.AthleteId,
                nameof(request.AthleteId),
                out var athleteId,
                out var err
            )
            || !AcademyWireMapping.TryDecryptRequired(
                _idEncryption,
                request.OfferingId,
                nameof(request.OfferingId),
                out var offeringId,
                out err
            )
        )
        {
            return this.ErrorResult(err!);
        }

        var command = new RequestTrialCommand(
            athleteId,
            offeringId,
            request.ScheduledDate,
            request.ScheduledTime
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? StatusCode(
                StatusCodes.Status201Created,
                AcademyWireMapping.MapTrial(_idEncryption, result.Value)
            )
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/evaluation")]
    [PermissionRequired("academy-trials.review")]
    [ProducesResponseType(typeof(TrialWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitEvaluation(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] SubmitEvaluationRequest request,
        CancellationToken ct = default
    )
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
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapTrial(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }

    [HttpPost("{id}/decision")]
    [PermissionRequired("academy-trials.update")]
    [ProducesResponseType(typeof(TrialWireResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DecideTrial(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] DecideTrialRequest request,
        CancellationToken ct = default
    )
    {
        var command = new DecideTrialCommand(
            id,
            request.Approved,
            request.Waitlisted,
            request.UserDecisionNotes
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Ok(AcademyWireMapping.MapTrial(_idEncryption, result.Value))
            : this.ErrorResult(result.Error);
    }
}

public sealed record RequestTrialRequest(
    string AthleteId,
    string OfferingId,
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

public sealed record DecideTrialRequest(bool Approved, bool Waitlisted, string? UserDecisionNotes);
