using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.Questions.DeleteOnboardingQuestion;

/// <summary>
/// Validator for DeleteOnboardingQuestionCommand.
/// </summary>
public sealed class DeleteOnboardingQuestionCommandValidator
    : AbstractValidator<DeleteOnboardingQuestionCommand>
{
    public DeleteOnboardingQuestionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
