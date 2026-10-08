using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;

/// <summary>
/// Validator for UpdateRecommendationRuleCommand.
/// </summary>
public sealed class UpdateRecommendationRuleCommandValidator
    : AbstractValidator<UpdateRecommendationRuleCommand>
{
    public UpdateRecommendationRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Name).NotEmpty().MaximumLength(200);
            RuleFor(v => v.EditionCategoryId).MaximumLength(200);
            RuleFor(v => v.ConditionJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ScoreBonus).NotEmpty();
            RuleFor(v => v.ReasonEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ReasonAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
