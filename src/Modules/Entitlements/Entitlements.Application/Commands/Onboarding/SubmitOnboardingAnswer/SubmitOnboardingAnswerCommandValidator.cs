using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.SubmitOnboardingAnswer;

/// <summary>
/// Defines utility methods and parameters for the Submit Onboarding Answer Command Validator component within the identity, billing, or system layers.
/// </summary>
public class SubmitOnboardingAnswerCommandValidator : AbstractValidator<SubmitOnboardingAnswerCommand>
{
    public SubmitOnboardingAnswerCommandValidator()
    {
            RuleFor(v => v.state).NotNull();
            RuleFor(v => v.FK).NotNull();
        }
}
