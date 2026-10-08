using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateFieldVisibilityRuleCommandValidator.
/// </summary>
public sealed class CreateFieldVisibilityRuleCommandValidator : AbstractValidator<CreateFieldVisibilityRuleCommand>
{
    public CreateFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.CustomFieldId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpressionJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
            RuleFor(v => v.R1).NotNull();
        }
}
