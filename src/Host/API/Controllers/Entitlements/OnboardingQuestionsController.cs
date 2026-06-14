using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Onboarding.Questions.CreateOnboardingQuestion;
using Entitlements.Application.Commands.Onboarding.Questions.UpdateOnboardingQuestion;
using Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestions;
using Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestionById;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding/questions")]
[BelongsToModule("Entitlements")]
[Authorize]
[AdminOnly]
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
    [ProducesResponseType(typeof(PagedResult<AdminOnboardingQuestionListResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQuestions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? categoryId = null,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetOnboardingQuestionsQuery(page, pageSize, search, categoryId, includeInactive), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Get a single onboarding question with all answer options.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("onboarding_questions.view")]
    [ProducesResponseType(typeof(AdminOnboardingQuestionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetQuestionById(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetOnboardingQuestionByIdQuery(id), ct);
        return result.IsSuccess
            ? Ok(result.Value)
            : NotFound(new { error = result.Error.Message });
    }

    /// <summary>Create a new onboarding question with answer options.</summary>
    [HttpPost]
    [PermissionRequired("onboarding_questions.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateQuestion(
        [FromBody] CreateOnboardingQuestionCommand command,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? Created($"/api/v1/onboarding/questions/{result.Value}", new { id = result.Value })
            : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Update an existing onboarding question and its answer options.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("onboarding_questions.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateQuestion(
        string id,
        [FromBody] UpdateOnboardingQuestionCommand command,
        CancellationToken ct = default)
    {
        var commandWithId = command with { Id = id };
        var result = await _mediator.Send(commandWithId, ct);
        return result.IsSuccess
            ? NoContent()
            : result.Error.Type == ErrorType.NotFound
                ? NotFound(new { error = result.Error.Message })
                : BadRequest(new { error = result.Error.Message });
    }

    /// <summary>Soft-delete an onboarding question (blocked for system questions).</summary>
    [HttpDelete("{id}")]
    [PermissionRequired("onboarding_questions.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteQuestion(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteOnboardingQuestionCommand(id), ct);
        return result.IsSuccess
            ? NoContent()
            : result.Error.Type == ErrorType.NotFound
                ? NotFound(new { error = result.Error.Message })
                : BadRequest(new { error = result.Error.Message });
    }
}
