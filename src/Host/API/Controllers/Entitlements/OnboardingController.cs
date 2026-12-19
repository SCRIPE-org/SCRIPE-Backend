using API.Extensions;
using API.Security;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Infrastructure.Architecture;
using Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;
using Entitlements.Application.Queries.Onboarding.GetOnboardingRecommendation;
using Entitlements.Application.Queries.Onboarding.GetSignupWelcomeContent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCaching;

namespace API.Controllers;

/// <summary>
/// Public onboarding flow endpoints — anonymous, rate-limited.
///
/// Flow:
///   1. GET /flow           â†’ Q1 (industry picker) or follow-up questions
///   2. GET /recommendation â†’ Deterministic rule-driven plan recommendation
///   3. POST /answer        â†’ Persist answer for resume + analytics
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/onboarding")]
[BelongsToModule("Entitlements")]
[AllowAnonymous]
[EnableRateLimiting("public-discovery")]
public class OnboardingController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IConfiguration? _configuration;

    public OnboardingController(ISender mediator, IConfiguration? configuration = null)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // ONBOARDING FLOW
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetFlow(
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? categoryId,
        [FromQuery] bool full = true,
        CancellationToken ct = default
    )
    {
        var lang = GetLang();

        // Full-graph signup mode applies only when no specific category was requested.
        var includeAllCategories = full && categoryId is null;
        OnboardingSessionGuard.EnsureSignedSessionCookie(HttpContext, _configuration);

        var result = await _mediator.Send(
            new GetOnboardingFlowQuery(categoryId, lang, includeAllCategories),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // WELCOME + TRUST CONTENT
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Returns the localized welcome + trust content for the signup welcome screen:
    /// headline, subcopy, primary CTA label, the "trusted by" counter, the compliance
    /// trust marks, and the customer-logo strip.
    ///
    /// Localized by the optional <paramref name="lang"/> query param ("en" | "ar");
    /// falls back to the Accept-Language header when not supplied. The set of trust
    /// marks/logos returned honors the Signup:TrustSignals:Mode flag (Seeded | Live).
    /// Anonymous + cacheable.
    /// </summary>
    [HttpGet("welcome-content")]
    [ProducesResponseType(typeof(SignupWelcomeContentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWelcomeContent(
        [FromQuery] string? lang,
        CancellationToken ct = default
    )
    {
        // Explicit ?lang= wins; otherwise resolve from Accept-Language.
        var resolvedLang = string.IsNullOrWhiteSpace(lang)
            ? GetLang()
            : (lang.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en");

        var result = await _mediator.Send(new GetSignupWelcomeContentQuery(resolvedLang), ct);

        // Requests with credentials bypass the host's response caching middleware.
        if (result.IsSuccess && HttpContext.Features.Get<IResponseCachingFeature>() is { } cache)
        {
            cache.VaryByQueryKeys = ["lang"];
            Response.Headers.Vary = "Accept-Language";
            Response.Headers.CacheControl = "public,max-age=300";
        }
        else
        {
            Response.Headers.CacheControl = "no-store";
        }

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // RECOMMENDATION ENGINE
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Runs the deterministic rule-driven scoring engine and returns the recommended edition.
    /// Answers are passed as query params in "questionKey:value1,value2" format.
    /// </summary>
    [HttpGet("recommendation")]
    [ProducesResponseType(typeof(OnboardingRecommendationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetRecommendation(
        [FromQuery] [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid? categoryId,
        [FromQuery] List<string>? answers, // format: "questionKey:value1,value2"
        CancellationToken ct = default
    )
    {
        var lang = GetLang();

        // Parse "questionKey:value1,value2" format into AnswerInput list
        var parsedAnswers = new List<AnswerInput>();
        if (answers != null)
        {
            foreach (var a in answers)
            {
                var idx = a.IndexOf(':');
                if (idx < 0)
                    continue;
                var key = a[..idx].Trim();
                var values = new List<string>();
                var parts = a[(idx + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    values.Add(part.Trim());
                }
                parsedAnswers.Add(new AnswerInput(key, values));
            }
        }

        var result = await _mediator.Send(
            new GetOnboardingRecommendationQuery(categoryId, parsedAnswers, lang),
            ct
        );

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // ANSWER PERSISTENCE
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    /// <summary>
    /// Persists a single onboarding answer for session resume and analytics.
    /// Idempotent: calling twice with the same session+key updates the answer.
    /// </summary>
    [HttpPost("answer")]
    [EnableRateLimiting("signup-status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SubmitAnswer(
        [FromBody] SubmitAnswerRequest request,
        CancellationToken ct = default
    )
    {
        var sessionRef = request.SessionRef?.Trim() ?? string.Empty;
        if (HttpContext is not null)
        {
            if (
                !OnboardingSessionGuard.TryValidateSignedSessionCookie(
                    HttpContext,
                    _configuration,
                    out var signedSessionId
                )
            )
            {
                return this.ForbiddenError("A valid onboarding session is required.");
            }

            sessionRef = $"{signedSessionId}:{sessionRef}";
        }

        var result = await _mediator.Send(
            new SubmitOnboardingAnswerCommand(sessionRef, request.QuestionKey, request.ValueJson),
            ct
        );

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
    // HELPERS
    // â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

    private string GetLang()
    {
        var acceptLang = Request.Headers.AcceptLanguage.ToString();
        return acceptLang.StartsWith("ar", StringComparison.OrdinalIgnoreCase) ? "ar" : "en";
    }
}

/// <summary>Request body for POST /onboarding/answer.</summary>
/// <summary>
/// Represents the SubmitAnswerRequest type.
/// </summary>
public sealed record SubmitAnswerRequest(string SessionRef, string QuestionKey, string ValueJson);
