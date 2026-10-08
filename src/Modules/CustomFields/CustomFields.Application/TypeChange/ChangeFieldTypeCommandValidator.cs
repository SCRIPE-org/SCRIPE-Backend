using FluentValidation;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Validator for ChangeFieldTypeCommand.
/// </summary>
public sealed class ChangeFieldTypeCommandValidator : AbstractValidator<ChangeFieldTypeCommand>
{
    public ChangeFieldTypeCommandValidator()
    {
            RuleFor(v => v.FieldId).NotEmpty();
    }
}
