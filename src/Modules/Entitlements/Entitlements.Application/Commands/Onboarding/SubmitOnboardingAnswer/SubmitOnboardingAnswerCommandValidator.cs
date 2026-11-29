using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Validator for SubmitOnboardingAnswerCommand.
/// </summary>
public sealed class SubmitOnboardingAnswerCommandValidator
    : AbstractValidator<SubmitOnboardingAnswerCommand>
{
    public SubmitOnboardingAnswerCommandValidator()
    {
        RuleFor(v => v.SessionRef)
            .NotEmpty()
            .MaximumLength(200)
            .Matches("^[a-zA-Z0-9_:-]{8,200}$")
            .WithMessage("Invalid onboarding session reference format.");
        RuleFor(v => v.QuestionKey)
            .NotEmpty()
            .MaximumLength(64)
            .Matches("^[a-zA-Z0-9_.-]{1,64}$")
            .WithMessage("Invalid onboarding question key format.");
        RuleFor(v => v.ValueJson).NotEmpty().MaximumLength(2000);
    }
}
