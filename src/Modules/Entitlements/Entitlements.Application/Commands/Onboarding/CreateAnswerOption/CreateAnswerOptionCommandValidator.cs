using Entitlements.Application.Commands.Onboarding;
using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.CreateAnswerOption;

/// <summary>
/// Defines utility methods and parameters for the Create Answer Option Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class CreateAnswerOptionCommandValidator : AbstractValidator<CreateAnswerOptionCommand>
{
    public CreateAnswerOptionCommandValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Value).NotEmpty().MaximumLength(200);
        RuleFor(x => x.LabelEn).NotEmpty().MaximumLength(500);
        RuleFor(x => x.LabelAr).NotEmpty().MaximumLength(500);
        RuleFor(x => x.SublabelEn).MaximumLength(500).When(x => x.SublabelEn != null);
        RuleFor(x => x.SublabelAr).MaximumLength(500).When(x => x.SublabelAr != null);
        RuleFor(x => x.IconKey).MaximumLength(100).When(x => x.IconKey != null);
        RuleFor(x => x.SignalWeight)
            .InclusiveBetween(
                OnboardingOptionValidation.MinSignalWeight,
                OnboardingOptionValidation.MaxSignalWeight);
        RuleFor(x => x.RelevanceBoost)
            .InclusiveBetween(
                OnboardingOptionValidation.MinRelevanceBoost,
                OnboardingOptionValidation.MaxRelevanceBoost);
    }
}
