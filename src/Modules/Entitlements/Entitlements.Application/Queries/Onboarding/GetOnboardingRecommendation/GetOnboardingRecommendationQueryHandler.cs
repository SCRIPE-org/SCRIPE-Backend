using Core.Application.Abstractions;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingRecommendation;

/// <summary>
/// Data-driven onboarding recommendation engine, aligned to the post-B4 question graph
/// (business_type, scale_{vertical}, priorities_{vertical}).
///
/// Flow:
///   1. Resolve the user's answers (business type, chosen scale, priorities, top priority)
///      from the submitted answer map using the NEW question keys.
///   2. Load the seeded option catalog (for SignalWeight + localized labels) and the live
///      public editions for the chosen vertical.
///   3. Hand the structured input to <see cref="IOnboardingRecommendationScorer"/> which
///      computes score = scaleFit + priorityCoverage and returns the best self-service
///      edition (or a flagged contact-sales edition).
///   4. Localize the scorer's reason codes into honest, answer-referencing strings.
///
/// Performance: reads the cached/seeded catalog only; no per-edition DB calls.
/// </summary>
public sealed class GetOnboardingRecommendationQueryHandler(
    IOnboardingQuestionRepository questionRepository,
    IPublicEditionProvider editionProvider,
    IOnboardingRecommendationScorer scorer,
    ILocalizer localizer
) : IRequestHandler<GetOnboardingRecommendationQuery, Result<OnboardingRecommendationDto>>
{
    public async Task<Result<OnboardingRecommendationDto>> Handle(
        GetOnboardingRecommendationQuery request,
        CancellationToken ct
    )
    {
        // ── 1. Answer map (new keys) ────────────────────────────────────────────────
        var answerMap = request.Answers.ToDictionary(
            a => a.QuestionKey,
            a => a.SelectedValues,
            StringComparer.OrdinalIgnoreCase
        );

        var businessType = FirstValue(answerMap, "business_type");

        // ── 2. Load the seeded graph (SignalWeight + localized labels) ──────────────
        var questions = await questionRepository.GetFullFlowAsync(ct);

        // Resolve the chosen scale option (scale_{vertical}) and priority options
        // (priorities_{vertical}) against the seeded catalog.
        var scaleKey = businessType is not null ? $"scale_{businessType}" : null;
        var prioritiesKey = businessType is not null ? $"priorities_{businessType}" : null;

        var scale = ResolveSingle(questions, answerMap, scaleKey, request.Lang);
        var priorities = ResolveMany(questions, answerMap, prioritiesKey, request.Lang);
        var topPriority = priorities.Count > 0 ? priorities[0] : null;

        // ── 3. Load editions for the chosen vertical (slug == category key) ─────────
        var editions = await editionProvider.GetPublicEditionsAsync(
            categoryKey: businessType, // null = score across all verticals
            currency: "USD",
            lang: request.Lang,
            ct: ct
        );

        if (editions is null || editions.Count == 0)
            return Result.Failure<OnboardingRecommendationDto>(
                Error.NotFound(
                    "onboarding.recommendation.no_editions",
                    "No editions are available for the requested vertical."
                )
            );

        // ── 4. Score ────────────────────────────────────────────────────────────────
        var result = scorer.Score(
            new OnboardingScoringInput(
                BusinessType: businessType,
                Scale: scale,
                Priorities: priorities,
                TopPriority: topPriority,
                Editions: editions,
                Lang: request.Lang
            )
        );

        // ── 5. Localize reasons (honest, referencing the user's own answers) ────────
        // localizer[key] looks up the template; InterpolateNamed replaces {name} placeholders
        // using the anonymous-object args from the scorer (reflection on property names).
        var reasons = result
            .Reasons.Select(r =>
            {
                var template = localizer[r.Key];
                return r.Args is null ? template : InterpolateNamed(template, r.Args);
            })
            .ToList();

        return Result<OnboardingRecommendationDto>.Success(
            new OnboardingRecommendationDto(
                RecommendedEditionId: result.Edition.Id,
                RecommendedEditionName: result.Edition.Name,
                Score: result.Score,
                Reasons: reasons,
                TierKey: TierKeyFor(result.Edition.Tier),
                IsSelfService: result.IsSelfService
            )
        );
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────

    private static string? FirstValue(
        IReadOnlyDictionary<string, IReadOnlyList<string>> answers,
        string key
    ) => answers.TryGetValue(key, out var values) && values.Count > 0 ? values[0] : null;

    /// <summary>Resolve the single chosen option for a single-select question into a ScoringOption.</summary>
    private static ScoringOption? ResolveSingle(
        IReadOnlyList<OnboardingQuestion> questions,
        IReadOnlyDictionary<string, IReadOnlyList<string>> answers,
        string? questionKey,
        string lang
    )
    {
        if (
            questionKey is null
            || !answers.TryGetValue(questionKey, out var selected)
            || selected.Count == 0
        )
            return null;

        var question = questions.FirstOrDefault(q =>
            string.Equals(q.Key, questionKey, StringComparison.OrdinalIgnoreCase)
        );
        if (question is null)
            return null;

        return MapOption(question, selected[0], lang);
    }

    /// <summary>Resolve the chosen options for a multi-select question, preserving pick order.</summary>
    private static IReadOnlyList<ScoringOption> ResolveMany(
        IReadOnlyList<OnboardingQuestion> questions,
        IReadOnlyDictionary<string, IReadOnlyList<string>> answers,
        string? questionKey,
        string lang
    )
    {
        if (
            questionKey is null
            || !answers.TryGetValue(questionKey, out var selected)
            || selected.Count == 0
        )
            return [];

        var question = questions.FirstOrDefault(q =>
            string.Equals(q.Key, questionKey, StringComparison.OrdinalIgnoreCase)
        );
        if (question is null)
            return [];

        return selected
            .Select(v => MapOption(question, v, lang))
            .Where(o => o is not null)
            .Select(o => o!)
            .ToList();
    }

    private static ScoringOption? MapOption(OnboardingQuestion question, string value, string lang)
    {
        var option = question.Options.FirstOrDefault(o =>
            string.Equals(o.Value, value, StringComparison.OrdinalIgnoreCase)
        );
        if (option is null)
            return null;

        var label = string.Equals(lang, "ar", StringComparison.OrdinalIgnoreCase)
            ? option.LabelAr
            : option.LabelEn;

        return new ScoringOption(option.Value, label, option.SignalWeight);
    }

    private static string TierKeyFor(int tier) =>
        tier switch
        {
            0 => "free",
            1 => "pro",
            2 => "ultra",
            _ => "enterprise",
        };

    /// <summary>
    /// Replace {propName} placeholders in a localizer template using reflection on
    /// the anonymous-object args produced by the scorer (e.g. new { scale, edition }).
    /// Falls back gracefully — unrecognized placeholders are left as-is.
    /// </summary>
    private static string InterpolateNamed(string template, object args)
    {
        foreach (var prop in args.GetType().GetProperties())
            template = template.Replace($"{{{prop.Name}}}", prop.GetValue(args)?.ToString() ?? "");
        return template;
    }
}
