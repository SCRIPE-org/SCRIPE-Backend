using Core.Application.Abstractions;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Pure, data-driven scorer for the signup onboarding recommendation.
///
/// Reads ONLY the seeded catalog passed in (no DB access) so it is fully unit-testable:
///   â€¢ the user's structured answers (business type, chosen scale, priorities, top priority);
///   â€¢ the seeded scale + priority options carrying SignalWeight (the demand signal);
///   â€¢ the live public editions with their tier + features.
///
/// score(edition) = scaleFit + priorityCoverage
///   scaleFit         â€” how well the edition's tier matches the demand implied by the
///                      chosen scale option's SignalWeight (bigger org â†’ higher tier).
///   priorityCoverage â€” sum over chosen priorities of (priority SignalWeight Ã— whether the
///                      edition's features cover that priority); the top priority is weighted
///                      highest.
///
/// Returns the highest-scoring SELF-SERVICE edition. If the best fit overall is a
/// contact-sales / Enterprise edition, it is still returned (with reasons) but flagged
/// IsSelfService=false so the frontend renders a contact-sales CTA instead of auto-selecting.
/// </summary>
public interface IOnboardingRecommendationScorer
{
    OnboardingRecommendationResult Score(OnboardingScoringInput input);
}

/// <summary>A single seeded answer option distilled to what scoring needs.</summary>
/// <summary>
/// Represents the ScoringOption type.
/// </summary>
public sealed record ScoringOption(
    string Value,
    string Label,
    int SignalWeight
);

/// <summary>
/// Everything the scorer needs, already loaded by the handler. Keeping this a plain
/// record (no entities, no EF types) keeps the scorer a pure function.
/// </summary>
public sealed record OnboardingScoringInput(
    string? BusinessType,
    /// <summary>The chosen scale option (from scale_{vertical}), or null if not answered.</summary>
    ScoringOption? Scale,
    /// <summary>The chosen priority options (from priorities_{vertical}), in pick order.</summary>
    IReadOnlyList<ScoringOption> Priorities,
    /// <summary>The first-picked priority (highest weight), or null if none.</summary>
    ScoringOption? TopPriority,
    IReadOnlyList<PublicEditionDto> Editions,
    string Lang
);

/// <summary>The scorer's verdict before the handler localizes + shapes the response DTO.</summary>
/// <summary>
/// Represents the OnboardingRecommendationResult type.
/// </summary>
public sealed record OnboardingRecommendationResult(
    PublicEditionDto Edition,
    int Score,
    /// <summary>Stable reason codes the handler maps to localized strings, with optional args.</summary>
    IReadOnlyList<ScoredReason> Reasons,
    bool IsSelfService
);

/// <summary>A reason code + the localization args that make it reference the user's own answers.</summary>
/// <summary>
/// Represents the ScoredReason type.
/// </summary>
public sealed record ScoredReason(
    string Key,
    object? Args = null
);
