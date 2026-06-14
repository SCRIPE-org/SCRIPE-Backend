using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingRecommendation;

/// <summary>
/// Evaluates all active <see cref="Entitlements.Domain.Entities.RecommendationRule"/> records
/// for the requested category against the user's submitted answers, scores each eligible edition,
/// and returns the highest-scoring edition as the recommendation.
///
/// Scoring formula per edition:
///   base   = edition.Tier * 100
///   bonus  = sum of ScoreBonus from rules whose condition matches AND whose optional
///            edition/tier targeting includes this edition
///
/// Rules with a pinned RecommendedEditionId are excluded from scoring because the
/// PublicEditionProvider exposes only AES-encrypted opaque string IDs — the raw Guid
/// is intentionally unavailable at this layer. Those rules are authored for future
/// admin-facing tooling that works with raw IDs.
///
/// IsFallback is set to true when zero rules matched across all editions,
/// indicating the result is purely tier-order-based.
/// </summary>
public sealed class GetOnboardingRecommendationQueryHandler(
    IRecommendationRuleRepository ruleRepository,
    IPublicEditionProvider editionProvider,
    IConditionMatcher conditionMatcher
) : IRequestHandler<GetOnboardingRecommendationQuery, Result<OnboardingRecommendationDto>>
{
    public async Task<Result<OnboardingRecommendationDto>> Handle(
        GetOnboardingRecommendationQuery request, CancellationToken ct)
    {
        // 1. Load rules and editions sequentially to avoid tuple-WhenAll complexity
        var rules = await ruleRepository.GetRulesForScoringAsync(request.CategoryId, ct);

        var categoryIdStr = request.CategoryId.HasValue
            ? request.CategoryId.Value.ToString()
            : null;

        var editions = await editionProvider.GetPublicEditionsAsync(
            categoryKey: categoryIdStr,
            currency: "USD",
            lang: request.Lang,
            ct: ct);

        if (editions == null || editions.Count == 0)
            return Result.Failure<OnboardingRecommendationDto>(
                Error.NotFound("onboarding.recommendation.no_editions", "No editions are available for the requested category."));

        // 2. Build answer map: QuestionKey → selected values
        var answerMap = request.Answers
            .ToDictionary(
                a => a.QuestionKey,
                a => (IReadOnlyList<string>)a.SelectedValues);

        // 3. Rules that pin to a specific edition by raw Guid cannot be resolved against
        //    the encrypted IDs returned by IPublicEditionProvider. Exclude them from
        //    general scoring — only tier-targeted or general (null/null) rules apply here.
        var applicableRules = rules
            .Where(r => r.RecommendedEditionId == null)
            .ToList();

        // 4. Score each edition
        var scores = new List<(PublicEditionDto Edition, int Score, List<RecommendationReasonDto> Reasons)>();
        bool anyRuleMatched = false;

        foreach (var edition in editions)
        {
            int score = edition.Tier * 100;
            var reasons = new List<RecommendationReasonDto>();

            foreach (var rule in applicableRules)
            {
                // Tier targeting: if the rule specifies a tier level, it only applies to editions at that tier
                bool targetsThisTier = rule.RecommendedTierLevel == null
                    || rule.RecommendedTierLevel == edition.Tier;

                if (!targetsThisTier)
                    continue;

                if (conditionMatcher.Matches(rule.ConditionJson, answerMap))
                {
                    score += rule.ScoreBonus;
                    anyRuleMatched = true;
                    reasons.Add(new RecommendationReasonDto(rule.ReasonEn, rule.ReasonAr));
                }
            }

            scores.Add((edition, score, reasons));
        }

        // 5. Pick the highest-scoring edition (stable: first wins on tie, matching priority order)
        var best = scores.MaxBy(s => s.Score)!;

        return Result<OnboardingRecommendationDto>.Success(new OnboardingRecommendationDto(
            RecommendedEditionId: best.Edition.Id,
            RecommendedEditionName: best.Edition.Name,
            RecommendedTierLevel: best.Edition.Tier,
            Score: best.Score,
            Reasons: best.Reasons,
            IsFallback: !anyRuleMatched));
    }
}
