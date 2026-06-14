using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;
using Entitlements.Application.Queries.Onboarding.GetOnboardingRecommendation;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Public onboarding flow endpoints — anonymous, rate-limited.
///
/// Flow:
///   1. GET /flow           → Q1 (industry picker) or follow-up questions
///   2. GET /recommendation → Deterministic rule-driven plan recommendation
///   3. POST /answer        → Persist answer for resume + analytics
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding")]
[BelongsToModule("Entitlements")]
[AllowAnonymous]
[EnableRateLimiting("per-user")]
public class OnboardingController : ControllerBase
{
    private readonly ISender _mediator;

    public OnboardingController(ISender mediator)
    {
        _mediator = mediator;
    }

    // ═══════════════════════════════════════════════════════════════
    // ONBOARDING FLOW
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Returns the onboarding question flow.
    ///
    /// Signup wizard (default): with no categoryId, returns the COMPLETE active graph —
    /// every vertical's questions (Q1 industry picker + all scale + all priority questions)
    /// with their options and visibility conditions in ONE payload, so the wizard evaluates
    /// all branching client-side with zero refetch.
    ///
    /// Category-scoped (admin/preview): pass categoryId to get only that category's questions.
    /// Pass full=false with no categoryId to get the legacy globals-only (Q1) payload.
    /// </summary>
    [HttpGet("flow")]
    [ProducesResponseType(typeof(OnboardingFlowDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetFlow(
        [FromQuery] Guid? categoryId,
        [FromQuery] bool full = true,
        CancellationToken ct = default)
    {
        var lang = GetLang();

        // Full-graph signup mode applies only when no specific category was requested.
        var includeAllCategories = full && categoryId is null;

        var result = await _mediator.Send(
            new GetOnboardingFlowQuery(categoryId, lang, includeAllCategories), ct);
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // RECOMMENDATION ENGINE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Runs the deterministic rule-driven scoring engine and returns the recommended edition.
    /// Answers are passed as query params in "questionKey:value1,value2" format.
    /// </summary>
    [HttpGet("recommendation")]
    [ProducesResponseType(typeof(OnboardingRecommendationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetRecommendation(
        [FromQuery] Guid? categoryId,
        [FromQuery] List<string>? answers,  // format: "questionKey:value1,value2"
        CancellationToken ct = default)
    {
        var lang = GetLang();

        // Parse "questionKey:value1,value2" format into AnswerInput list
        var parsedAnswers = (answers ?? [])
            .Select(a =>
            {
                var idx = a.IndexOf(':');
                if (idx < 0) return null;
                var key = a[..idx].Trim();
                var values = a[(idx + 1)..]
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => v.Trim())
                    .ToList();
                return new AnswerInput(key, values);
            })
            .Where(a => a != null)
            .Select(a => a!)
            .ToList();

        var result = await _mediator.Send(
            new GetOnboardingRecommendationQuery(categoryId, parsedAnswers, lang), ct);

        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // ANSWER PERSISTENCE
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Persists a single onboarding answer for session resume and analytics.
    /// Idempotent: calling twice with the same session+key updates the answer.
    /// </summary>
    [HttpPost("answer")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitAnswer(
        [FromBody] SubmitAnswerRequest request,
        CancellationToken ct = default)
    {
        var result = await _mediator.Send(
            new SubmitOnboardingAnswerCommand(request.SessionRef, request.QuestionKey, request.ValueJson), ct);

        return result.IsSuccess ? NoContent() : BadRequest(new { error = result.Error.Message });
    }

    // ═══════════════════════════════════════════════════════════════
    // HELPERS
    // ═══════════════════════════════════════════════════════════════

    private string GetLang()
    {
        var acceptLang = Request.Headers["Accept-Language"].ToString();
        return acceptLang.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
    }
}

/// <summary>Request body for POST /onboarding/answer.</summary>
public sealed record SubmitAnswerRequest(
    string SessionRef,
    string QuestionKey,
    string ValueJson
);
