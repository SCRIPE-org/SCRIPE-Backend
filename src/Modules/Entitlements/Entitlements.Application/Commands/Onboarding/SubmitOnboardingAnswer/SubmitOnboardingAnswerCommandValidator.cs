using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Defines utility methods and parameters for the Submit Onboarding Answer Command Validator component within the identity, billing, or system layers.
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
