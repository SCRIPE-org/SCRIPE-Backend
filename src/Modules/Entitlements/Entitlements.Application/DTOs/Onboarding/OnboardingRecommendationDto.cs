namespace Entitlements.Application.DTOs.Onboarding;

/// <summary>
/// Result of the data-driven onboarding recommendation engine.
///
/// Contract is aligned with the signup frontend:
///   { recommendedEditionId, recommendedEditionName, score, reasons[] }
/// with two additive, optional diagnostic fields (tierKey, isSelfService).
/// </summary>
public sealed record OnboardingRecommendationDto(
    /// <summary>AES-encrypted edition ID (matches PublicEditionDto.Id).</summary>
    string RecommendedEditionId,
    string RecommendedEditionName,
    int Score,
    /// <summary>Honest, localized reasons referencing the user's own answers.</summary>
    IReadOnlyList<string> Reasons,
    /// <summary>Tier label of the recommended edition: "free" | "pro" | "ultra" | "enterprise".</summary>
    string TierKey,
    /// <summary>
    /// False when the best-fit edition is contact-sales / Enterprise. The frontend keeps it
    /// non-self-service (renders a contact-sales CTA) and never auto-selects it at checkout.
    /// </summary>
    bool IsSelfService
);
