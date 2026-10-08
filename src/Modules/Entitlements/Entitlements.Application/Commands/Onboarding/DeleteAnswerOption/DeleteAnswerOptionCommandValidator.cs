using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;

/// <summary>
/// Validator for DeleteAnswerOptionCommandValidator.
/// </summary>
public sealed class DeleteAnswerOptionCommandValidator : AbstractValidator<DeleteAnswerOptionCommand>
{
    public DeleteAnswerOptionCommandValidator()
    {
            RuleFor(v => v.QuestionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OptionId).NotEmpty().MaximumLength(200);
        }
}
