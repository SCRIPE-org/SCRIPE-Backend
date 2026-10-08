using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Validator for SubmitOnboardingAnswerCommand.
/// </summary>
public sealed class SubmitOnboardingAnswerCommandValidator : AbstractValidator<SubmitOnboardingAnswerCommand>
{
    public SubmitOnboardingAnswerCommandValidator()
    {
            RuleFor(v => v.SessionRef).NotEmpty().MaximumLength(200);
            RuleFor(v => v.QuestionKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ValueJson).NotEmpty().MaximumLength(2000);
    }
}
