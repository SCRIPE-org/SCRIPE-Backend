using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for CreateFieldVisibilityRuleCommand.
/// </summary>
public sealed class CreateFieldVisibilityRuleCommandValidator : AbstractValidator<CreateFieldVisibilityRuleCommand>
{
    public CreateFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.CustomFieldId).NotEmpty();
            RuleFor(v => v.ExpressionJson).NotEmpty().MaximumLength(200);
    }
}
