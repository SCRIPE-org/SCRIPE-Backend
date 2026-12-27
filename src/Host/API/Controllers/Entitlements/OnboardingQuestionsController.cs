using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Onboarding.CreateAnswerOption;
using Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;
using Entitlements.Application.Commands.Onboarding.Questions.CreateOnboardingQuestion;
using Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;
using Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;
using Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;
using Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;
using Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestionById;
using Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding/questions")]
[BelongsToModule("Entitlements")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class OnboardingQuestionsController : ControllerBase
{
    private readonly ISender _mediator;

    public OnboardingQuestionsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>Get paginated list of onboarding questions.</summary>
    [HttpGet]
    [PermissionRequired("onboarding_questions.view")]
    [ProducesResponseType(
        typeof(PagedResult<UserOnboardingQuestionListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetQuestions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetOnboardingQuestionsQuery(page, pageSize, search, categoryId, includeInactive),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Get a single onboarding question with all answer options.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("onboarding_questions.view")]
    [ProducesResponseType(typeof(UserOnboardingQuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetQuestionById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetOnboardingQuestionByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new onboarding question with answer options.</summary>
    [HttpPost]
    [PermissionRequired("onboarding_questions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateQuestion(
        [FromBody] CreateOnboardingQuestionCommand command,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/onboarding/questions/{result.Value}", new { id = result.Value })
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update an existing onboarding question and its answer options.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateQuestion(
        string id,
        [FromBody] UpdateOnboardingQuestionCommand command,
        CancellationToken ct = default
    )
    {
        var commandWithId = command with { Id = id };
        var result = await _mediator.Send(commandWithId, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Soft-delete an onboarding question (blocked for system questions).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("onboarding_questions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteQuestion(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteOnboardingQuestionCommand(id), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // ── Answer Options ────────────────────────────────────────────────────────

    /// <summary>Get all answer options under a question.</summary>
    [HttpGet("{questionId}/options")]
    [PermissionRequired("onboarding_questions.view")]
    [ProducesResponseType(
        typeof(IReadOnlyList<UserAnswerOptionResponse>),
        StatusCodes.Status200OK
    )]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOptions(string questionId, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetOnboardingQuestionByIdQuery(questionId), ct);
        return result.IsSuccess ? Ok(result.Value.Options) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a new answer option under a question.</summary>
    [HttpPost("{questionId}/options")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateOption(
        string questionId,
        [FromBody] CreateAnswerOptionRequest body,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new CreateAnswerOptionCommand(
                QuestionId: questionId,
                Value: body.Value,
                LabelEn: body.LabelEn,
                LabelAr: body.LabelAr,
                SublabelEn: body.SublabelEn,
                SublabelAr: body.SublabelAr,
                IconKey: body.IconKey,
                SignalWeight: body.SignalWeight,
                RelevanceBoost: body.RelevanceBoost
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return Created(
            $"/api/v1/onboarding/questions/{questionId}/options/{result.Value}",
            new { id = result.Value }
        );
    }

    /// <summary>Update an answer option.</summary>
    [HttpPut("{questionId}/options/{optionId}")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateOption(
        string questionId,
        string optionId,
        [FromBody] UpdateAnswerOptionRequest body,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new UpdateAnswerOptionCommand(
                QuestionId: questionId,
                OptionId: optionId,
                Value: body.Value,
                LabelEn: body.LabelEn,
                LabelAr: body.LabelAr,
                SublabelEn: body.SublabelEn,
                SublabelAr: body.SublabelAr,
                IconKey: body.IconKey,
                SignalWeight: body.SignalWeight,
                RelevanceBoost: body.RelevanceBoost
            ),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }

    /// <summary>Soft-delete an answer option.</summary>
    [HttpDelete("{questionId}/options/{optionId}")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteOption(
        string questionId,
        string optionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new DeleteAnswerOptionCommand(questionId, optionId), ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Reorder answer options within a question.</summary>
    [HttpPut("{questionId}/options/reorder")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReorderOptions(
        string questionId,
        [FromBody] ReorderOptionsRequest body,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new ReorderAnswerOptionsCommand(questionId, body.OrderedOptionIds),
            ct
        );
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Replace all visibility conditions on an answer option.</summary>
    [HttpPut("{questionId}/options/{optionId}/conditions")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOptionConditions(
        string questionId,
        string optionId,
        [FromBody] UpdateConditionsRequest body,
        CancellationToken ct = default
    )
    {
        var conditions = new List<AnswerOptionConditionDto>();
        foreach (var c in body.Conditions)
        {
            conditions.Add(
                new AnswerOptionConditionDto(c.DependsOnQuestionKey, c.MatchValues, c.MatchMode)
            );
        }

        var result = await _mediator.Send(
            new UpdateAnswerOptionConditionsCommand(OptionId: optionId, Conditions: conditions),
            ct
        );

        if (!result.IsSuccess)
            return this.ErrorResult(result.Error);

        return NoContent();
    }
}

// ── Request bodies ────────────────────────────────────────────────────────────

/// <summary>
/// Represents the CreateAnswerOptionRequest type.
/// </summary>
public sealed record CreateAnswerOptionRequest(
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn = null,
    string? SublabelAr = null,
    string? IconKey = null,
    int SignalWeight = 0,
    int RelevanceBoost = 0
);

/// <summary>
/// Represents the UpdateAnswerOptionRequest type.
/// </summary>
public sealed record UpdateAnswerOptionRequest(
    string Value,
    string LabelEn,
    string LabelAr,
    string? SublabelEn = null,
    string? SublabelAr = null,
    string? IconKey = null,
    int SignalWeight = 0,
    int RelevanceBoost = 0
);

/// <summary>
/// Represents the ReorderOptionsRequest type.
/// </summary>
public sealed record ReorderOptionsRequest(IReadOnlyList<string> OrderedOptionIds);

/// <summary>
/// Represents the UpdateConditionsRequest type.
/// </summary>
public sealed record UpdateConditionsRequest(IReadOnlyList<ConditionBody> Conditions);

/// <summary>
/// Represents the ConditionBody type.
/// </summary>
public sealed record ConditionBody(
    string DependsOnQuestionKey,
    IReadOnlyList<string> MatchValues,
    string MatchMode = "AnyOf"
);
