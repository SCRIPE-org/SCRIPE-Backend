using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Defines the Submit Onboarding Answer Command Validator type in the Entitlements module.
/// </summary>
public class SubmitOnboardingAnswerCommandValidator : AbstractValidator<SubmitOnboardingAnswerCommand>
{
    public SubmitOnboardingAnswerCommandValidator()
    {
        RuleFor(x => x.SessionRef)
            .NotEmpty().WithMessage("SessionRef is required")
            .MaximumLength(256).WithMessage("SessionRef must not exceed 256 characters");

        RuleFor(x => x.QuestionKey)
            .NotEmpty().WithMessage("QuestionKey is required")
            .MaximumLength(100).WithMessage("QuestionKey must not exceed 100 characters");

        RuleFor(x => x.ValueJson)
            .NotEmpty().WithMessage("ValueJson is required")
            .MaximumLength(4000).WithMessage("ValueJson must not exceed 4000 characters");
    }
}
