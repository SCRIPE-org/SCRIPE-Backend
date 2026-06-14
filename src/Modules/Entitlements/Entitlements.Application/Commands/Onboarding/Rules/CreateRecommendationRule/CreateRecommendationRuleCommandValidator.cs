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
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ConditionJson)
            .NotEmpty()
            .MaximumLength(4000);

        RuleFor(x => x.ReasonEn)
            .NotEmpty()
            .MaximumLength(1000);

        RuleFor(x => x.ReasonAr)
            .NotEmpty()
            .MaximumLength(1000);

        RuleFor(x => x.ScoreBonus)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.Priority)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.RecommendedTierLevel)
            .InclusiveBetween(0, 3)
            .When(x => x.RecommendedTierLevel.HasValue);
    }
}
