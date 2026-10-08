using FluentValidation;

namespace Entitlements.Application.Commands.Onboarding.UpdateAnswerOptionConditions;

/// <summary>
/// Validator for UpdateAnswerOptionConditionsCommandValidator.
/// </summary>
public sealed class UpdateAnswerOptionConditionsCommandValidator : AbstractValidator<UpdateAnswerOptionConditionsCommand>
{
    public UpdateAnswerOptionConditionsCommandValidator()
    {
            RuleFor(v => v.OptionId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Conditions).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
