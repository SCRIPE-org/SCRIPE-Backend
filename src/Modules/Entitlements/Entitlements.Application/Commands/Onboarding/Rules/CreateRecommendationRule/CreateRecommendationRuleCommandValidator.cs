using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Rules.CreateRecommendationRule;

/// <summary>
/// Validator for CreateRecommendationRuleCommand.
/// </summary>
public sealed class CreateRecommendationRuleCommandValidator
    : AbstractValidator<CreateRecommendationRuleCommand>
{
    public CreateRecommendationRuleCommandValidator()
    {
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EditionCategoryId).MaximumLength(200);
            RuleFor(v => v.ConditionJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ScoreBonus).NotEmpty();
            RuleFor(v => v.ReasonEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReasonAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
        }
}
