using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Rules.DeleteRecommendationRule;

/// <summary>
/// Validator for DeleteRecommendationRuleCommand.
/// </summary>
public sealed class DeleteRecommendationRuleCommandValidator : AbstractValidator<DeleteRecommendationRuleCommand>
{
    public DeleteRecommendationRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
