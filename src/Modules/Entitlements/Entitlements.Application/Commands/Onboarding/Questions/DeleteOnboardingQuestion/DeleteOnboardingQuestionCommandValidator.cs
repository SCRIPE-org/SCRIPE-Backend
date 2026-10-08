using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;

/// <summary>
/// Validator for DeleteOnboardingQuestionCommandValidator.
/// </summary>
public sealed class DeleteOnboardingQuestionCommandValidator : AbstractValidator<DeleteOnboardingQuestionCommand>
{
    public DeleteOnboardingQuestionCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
        }
}
