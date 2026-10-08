using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Validator for DeleteRecommendationRuleCommandValidator.
/// </summary>
public sealed class DeleteRecommendationRuleCommandValidator : AbstractValidator<DeleteRecommendationRuleCommand>
{
    public DeleteRecommendationRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
