using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateFieldVisibilityRuleCommand.
/// </summary>
public sealed class UpdateFieldVisibilityRuleCommandValidator : AbstractValidator<UpdateFieldVisibilityRuleCommand>
{
    public UpdateFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.ExpressionJson).NotEmpty().MaximumLength(200);
    }
}
