using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;

/// <summary>
/// Validator for UpdateRecommendationRuleCommand.
/// </summary>
public sealed class UpdateRecommendationRuleCommandValidator : AbstractValidator<UpdateRecommendationRuleCommand>
{
    public UpdateRecommendationRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ConditionJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReasonEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReasonAr).NotEmpty().MaximumLength(200);
    }
}
