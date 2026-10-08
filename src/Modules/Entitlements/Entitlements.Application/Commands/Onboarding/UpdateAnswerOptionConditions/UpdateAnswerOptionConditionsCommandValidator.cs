using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;

/// <summary>
/// Validator for UpdateAnswerOptionConditionsCommand.
/// </summary>
public sealed class UpdateAnswerOptionConditionsCommandValidator : AbstractValidator<UpdateAnswerOptionConditionsCommand>
{
    public UpdateAnswerOptionConditionsCommandValidator()
    {
            RuleFor(v => v.OptionId).NotEmpty();
            RuleFor(v => v.Conditions).NotNull();
    }
}
