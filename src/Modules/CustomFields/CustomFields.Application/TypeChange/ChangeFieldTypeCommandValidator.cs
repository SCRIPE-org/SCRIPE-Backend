using FluentValidation;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Validator for ChangeFieldTypeCommandValidator.
/// </summary>
public sealed class ChangeFieldTypeCommandValidator : AbstractValidator<ChangeFieldTypeCommand>
{
    public ChangeFieldTypeCommandValidator()
    {
            RuleFor(v => v.FieldId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TargetType).NotNull();
            RuleFor(v => v.false).NotNull();
        }
}
