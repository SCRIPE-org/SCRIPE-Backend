using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;

/// <summary>
/// Validator for DeleteAnswerOptionCommand.
/// </summary>
public sealed class DeleteAnswerOptionCommandValidator : AbstractValidator<DeleteAnswerOptionCommand>
{
    public DeleteAnswerOptionCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty();
            RuleFor(v => v.OptionId).NotEmpty();
    }
}
