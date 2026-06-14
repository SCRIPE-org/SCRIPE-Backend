using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs.Onboarding;

namespace Entitlements.Application.Queries.Onboarding.Questions.GetOnboardingQuestions;

/// <summary>
/// Query to retrieve a paginated list of OnboardingQuestions for admin management.
/// </summary>
public sealed record GetOnboardingQuestionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? CategoryId = null,
    bool IncludeInactive = false
) : IQuery<Result<PagedResult<AdminOnboardingQuestionListResponse>>>;
