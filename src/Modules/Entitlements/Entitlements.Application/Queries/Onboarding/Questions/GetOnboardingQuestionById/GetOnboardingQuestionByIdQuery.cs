using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestionById;

/// <summary>
/// Query to retrieve full details of a single OnboardingQuestion by encrypted ID.
/// </summary>
public sealed record GetOnboardingQuestionByIdQuery(string Id)
    : IQuery<Result<AdminOnboardingQuestionResponse>>,
        ICacheable
{
    public string CacheKey => $"OnboardingQuestions:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
