using Entitlements.Application.Commands.Onboarding;
using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Questions.CreateOnboardingQuestion;

/// <summary>
/// Validator for CreateOnboardingQuestionCommand.
/// </summary>
public sealed class CreateOnboardingQuestionCommandValidator
    : AbstractValidator<CreateOnboardingQuestionCommand>
{
    public CreateOnboardingQuestionCommandValidator()
    {
        RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
        RuleFor(v => v.QuestionType).NotEmpty().MaximumLength(200);
        RuleFor(v => v.DependsOnQuestionKey)
            .MaximumLength(200)
            .When(v => v.DependsOnQuestionKey != null);
        RuleFor(v => v.DependsOnAnswerValue)
            .MaximumLength(200)
            .When(v => v.DependsOnAnswerValue != null);
        RuleFor(v => v.LabelEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.LabelAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.HintEn).MaximumLength(200).When(v => v.HintEn != null);
        RuleFor(v => v.HintAr).MaximumLength(200).When(v => v.HintAr != null);
        RuleFor(v => v.IconKey).MaximumLength(200).When(v => v.IconKey != null);
        RuleFor(v => v.Options).NotNull();
    }
}
