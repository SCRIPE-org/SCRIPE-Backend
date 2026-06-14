using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;

/// <summary>
/// Query to retrieve the onboarding question flow.
///
/// Three modes:
///   • IncludeAllCategories = true  → the COMPLETE active graph: every vertical's questions
///     (globals + all categories) with options + conditions in ONE payload. The signup
///     wizard uses this so it can evaluate all branching client-side with zero refetch.
///   • CategoryId == null (and IncludeAllCategories = false) → global questions only (the
///     legacy Q1-only picker behaviour).
///   • CategoryId provided → active follow-up questions scoped to that category.
///
/// IncludeAllCategories takes precedence over CategoryId when set.
/// </summary>
public sealed record GetOnboardingFlowQuery(
    Guid? CategoryId = null,
    string Lang = "en",
    bool IncludeAllCategories = false
) : IQuery<Result<OnboardingFlowDto>>;
