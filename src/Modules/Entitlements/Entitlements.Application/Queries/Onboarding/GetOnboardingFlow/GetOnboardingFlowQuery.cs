using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;

/// <summary>
/// Query to retrieve the onboarding question flow.
/// When CategoryId is null, returns Q1 (the industry/category picker step).
/// When CategoryId is provided, returns all active follow-up questions scoped to that category.
/// </summary>
public sealed record GetOnboardingFlowQuery(
    Guid? CategoryId = null,
    string Lang = "en"
) : IQuery<Result<OnboardingFlowDto>>;
