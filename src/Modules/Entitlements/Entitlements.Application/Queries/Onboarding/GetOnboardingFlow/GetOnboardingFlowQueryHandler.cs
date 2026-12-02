using Entitlements.Application.DTOs.Onboarding;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Onboarding.GetOnboardingFlow;

/// <summary>
/// Handler for the GetOnboardingFlowQuery.
/// Returns the onboarding question flow with localized labels based on the requested language.
/// </summary>
public sealed class GetOnboardingFlowQueryHandler(IOnboardingQuestionRepository questionRepository)
    : IRequestHandler<GetOnboardingFlowQuery, Result<OnboardingFlowDto>>
{
    public async Task<Result<OnboardingFlowDto>> Handle(
        GetOnboardingFlowQuery request,
        CancellationToken ct
    )
    {
        // Full-graph signup mode returns every vertical's questions in one payload;
        // otherwise fall back to the category-scoped (or globals-only) behaviour.
        var questions = request.IncludeAllCategories
            ? await questionRepository.GetFullFlowAsync(ct)
            : await questionRepository.GetFlowAsync(request.CategoryId, ct);

        var dtos = questions
            .Select(q => new OnboardingQuestionDto(
                Id: q.Id,
                Key: q.Key,
                QuestionType: q.QuestionType == QuestionType.MultiSelect ? "multi" : "single",
                MinSelections: q.MinSelections,
                MaxSelections: q.MaxSelections,
                IsRequired: q.IsRequired,
                SortOrder: q.SortOrder,
                DependsOnQuestionKey: q.DependsOnQuestionKey,
                DependsOnAnswerValue: q.DependsOnAnswerValue,
                Label: request.Lang == "ar" ? q.LabelAr : q.LabelEn,
                Hint: request.Lang == "ar" ? q.HintAr : q.HintEn,
                IconKey: q.IconKey,
                Options: q.Options.OrderBy(o => o.SortOrder)
                    .Select(o => new OnboardingAnswerOptionDto(
                        Id: o.Id,
                        Value: o.Value,
                        Label: request.Lang == "ar" ? o.LabelAr : o.LabelEn,
                        Sublabel: request.Lang == "ar" ? o.SublabelAr : o.SublabelEn,
                        IconKey: o.IconKey,
                        SortOrder: o.SortOrder,
                        RelevanceBoost: o.RelevanceBoost,
                        Conditions: o.Conditions.Select(c => new OnboardingAnswerOptionConditionDto(
                                DependsOnQuestionKey: c.DependsOnQuestionKey,
                                MatchValues: c.MatchValues,
                                MatchMode: c.MatchMode.ToString()
                            ))
                            .ToList()
                    ))
                    .ToList()
            ))
            .ToList();

        return Result<OnboardingFlowDto>.Success(new OnboardingFlowDto(dtos));
    }
}
