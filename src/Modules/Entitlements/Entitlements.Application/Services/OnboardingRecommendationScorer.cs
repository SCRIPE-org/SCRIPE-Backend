using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Services;

/// <summary>
/// Data-driven implementation of <see cref="IOnboardingRecommendationScorer"/>.
///
/// Pure function — no DB, no infrastructure. Deterministic: the same input always
/// produces the same recommendation. See the interface for the scoring model.
/// </summary>
public sealed class OnboardingRecommendationScorer : IOnboardingRecommendationScorer
{
    // ── Tunable weights ──────────────────────────────────────────────────────────
    // scaleFit: how strongly the chosen scale's demand should pull toward a tier.
    private const int ScaleFitPerTierMatch = 60; // reward per tier-step the edition meets demand
    private const int ScaleFitOvershootPenalty = 25; // penalty per tier the edition exceeds demand

    // priorityCoverage: a covered priority contributes its SignalWeight times these multipliers.
    private const int TopPriorityMultiplier = 3; // the user's first pick counts most
    private const int OtherPriorityMultiplier = 1;

    /// <summary>
    /// Demand band implied by a scale option's SignalWeight → the tier that best serves it.
    /// SignalWeights are seeded ascending with org size (e.g. general solo=0 … 200_plus=50;
    /// healthcare clinic=10 … network=55). We bucket them into the 0–3 tier ladder.
    /// </summary>
    private static int DemandTierFor(int signalWeight) =>
        signalWeight switch
        {
            <= 5 => 0, // tiny (solo) → Free
            <= 20 => 1, // small → Pro
            <= 40 => 2, // mid/large → Ultra
            _ => 3, // very large / multi-site → Enterprise
        };

    public OnboardingRecommendationResult Score(OnboardingScoringInput input)
    {
        if (input.Editions.Count == 0)
            throw new ArgumentException(
                "At least one edition is required to score.",
                nameof(input)
            );

        var demandTier = input.Scale is not null ? DemandTierFor(input.Scale.SignalWeight) : 0;

        var scored = input
            .Editions.Select(edition => ScoreEdition(edition, input, demandTier))
            .ToList();

        // Best overall fit (across all editions, including contact-sales / Enterprise).
        var bestOverall = scored
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Edition.Tier) // tie-break: prefer the lower (cheaper) tier
            .First();

        // Best self-service fit — what we actually recommend for auto-selection.
        var bestSelfService = scored
            .Where(s => IsSelfService(s.Edition))
            .OrderByDescending(s => s.Score)
            .ThenBy(s => s.Edition.Tier)
            .FirstOrDefault();

        // If the strongest fit is a contact-sales/Enterprise edition AND it clearly beats the
        // best self-service option, surface it (non-self-service). Otherwise recommend the top
        // self-service edition.
        EditionScore chosen;
        bool isSelfService;
        if (bestSelfService is null)
        {
            chosen = bestOverall;
            isSelfService = IsSelfService(bestOverall.Edition);
        }
        else if (!IsSelfService(bestOverall.Edition) && bestOverall.Score > bestSelfService.Score)
        {
            chosen = bestOverall;
            isSelfService = false;
        }
        else
        {
            chosen = bestSelfService;
            isSelfService = true;
        }

        var reasons = BuildReasons(chosen, input, isSelfService);

        return new OnboardingRecommendationResult(
            Edition: chosen.Edition,
            Score: chosen.Score,
            Reasons: reasons,
            IsSelfService: isSelfService
        );
    }

    // ── Per-edition scoring ──────────────────────────────────────────────────────

    private sealed record EditionScore(
        PublicEditionDto Edition,
        int Score,
        int ScaleFit,
        int PriorityCoverage,
        IReadOnlyList<ScoringOption> CoveredPriorities
    );

    private static EditionScore ScoreEdition(
        PublicEditionDto edition,
        OnboardingScoringInput input,
        int demandTier
    )
    {
        // ── scaleFit ──────────────────────────────────────────────────────────────
        // Reward editions whose tier reaches the demanded tier; penalise overshoot so we
        // don't push a solo user onto Enterprise.
        int scaleFit;
        if (input.Scale is null)
        {
            scaleFit = 0;
        }
        else if (edition.Tier <= demandTier)
        {
            scaleFit = edition.Tier * ScaleFitPerTierMatch; // closer to demand = higher
        }
        else
        {
            scaleFit =
                demandTier * ScaleFitPerTierMatch
                - (edition.Tier - demandTier) * ScaleFitOvershootPenalty;
        }

        // ── priorityCoverage ───────────────────────────────────────────────────────
        var featureText = BuildFeatureText(edition);
        int priorityCoverage = 0;
        var covered = new List<ScoringOption>();

        foreach (var priority in input.Priorities)
        {
            if (!FeaturesCover(featureText, priority.Value))
                continue;

            var isTop =
                input.TopPriority is not null
                && string.Equals(
                    priority.Value,
                    input.TopPriority.Value,
                    StringComparison.OrdinalIgnoreCase
                );
            var multiplier = isTop ? TopPriorityMultiplier : OtherPriorityMultiplier;

            // SignalWeight is the seeded demand strength of the priority; weight by importance.
            priorityCoverage += Math.Max(priority.SignalWeight, 1) * multiplier;
            covered.Add(priority);
        }

        return new EditionScore(
            Edition: edition,
            Score: scaleFit + priorityCoverage,
            ScaleFit: scaleFit,
            PriorityCoverage: priorityCoverage,
            CoveredPriorities: covered
        );
    }

    /// <summary>
    /// A priority is "covered" when the edition exposes a feature whose name/label/category
    /// matches the priority. We match on the priority value's tokens (e.g. "compliance_hipaa"
    /// → "compliance", "hipaa") against the edition's concatenated feature text.
    /// </summary>
    private static bool FeaturesCover(string featureText, string priorityValue)
    {
        foreach (var token in Tokenize(priorityValue))
        {
            if (token.Length >= 3 && featureText.Contains(token, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    private static IEnumerable<string> Tokenize(string value) =>
        value
            .ToLowerInvariant()
            .Split(
                ['_', '-', ' '],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );

    private static string BuildFeatureText(PublicEditionDto edition)
    {
        var parts = edition
            .AllFeatures.SelectMany(f =>
                new[] { f.Name, f.DisplayLabelEn ?? string.Empty, f.Category }
            )
            .Append(edition.Tagline ?? string.Empty)
            .Append(edition.Badge ?? string.Empty);
        return string.Join(" ", parts).ToLowerInvariant();
    }

    private static bool IsSelfService(PublicEditionDto e) =>
        !string.Equals(e.CheckoutMode, "contact-sales", StringComparison.OrdinalIgnoreCase);

    // ── Reason building (codes only — handler localizes) ───────────────────────────

    private static IReadOnlyList<ScoredReason> BuildReasons(
        EditionScore chosen,
        OnboardingScoringInput input,
        bool isSelfService
    )
    {
        var reasons = new List<ScoredReason>();

        // Scale reason — references the user's chosen scale label.
        if (input.Scale is not null)
        {
            reasons.Add(
                new ScoredReason(
                    "onboarding.recommendation.reason.scale",
                    new { scale = input.Scale.Label, edition = chosen.Edition.Name }
                )
            );
        }

        // Covered-priority reasons — top priority first, then the rest (cap at 3 total).
        var orderedCovered = chosen
            .CoveredPriorities.OrderByDescending(p =>
                input.TopPriority is not null
                && string.Equals(
                    p.Value,
                    input.TopPriority.Value,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .ThenByDescending(p => p.SignalWeight)
            .Take(3)
            .ToList();

        foreach (var priority in orderedCovered)
        {
            reasons.Add(
                new ScoredReason(
                    "onboarding.recommendation.reason.covers",
                    new { priority = priority.Label, edition = chosen.Edition.Name }
                )
            );
        }

        // If we surfaced a contact-sales edition, say so honestly.
        if (!isSelfService)
        {
            reasons.Add(
                new ScoredReason(
                    "onboarding.recommendation.reason.contact_sales",
                    new { edition = chosen.Edition.Name }
                )
            );
        }

        // Always include a closing rationale so reasons[] is never empty.
        if (reasons.Count == 0)
        {
            reasons.Add(
                new ScoredReason(
                    "onboarding.recommendation.reason.general",
                    new { edition = chosen.Edition.Name }
                )
            );
        }

        return reasons;
    }
}
