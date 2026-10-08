using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for UpdateFieldVisibilityRuleCommandValidator.
/// </summary>
public sealed class UpdateFieldVisibilityRuleCommandValidator : AbstractValidator<UpdateFieldVisibilityRuleCommand>
{
    public UpdateFieldVisibilityRuleCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.ExpressionJson).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Priority).NotEmpty();
            RuleFor(v => v.null).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
