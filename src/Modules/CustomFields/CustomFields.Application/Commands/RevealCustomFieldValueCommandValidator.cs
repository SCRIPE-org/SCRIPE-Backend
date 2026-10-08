using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RevealCustomFieldValueCommand.
/// </summary>
public sealed class RevealCustomFieldValueCommandValidator : AbstractValidator<RevealCustomFieldValueCommand>
{
    public RevealCustomFieldValueCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OwnerId).NotEmpty();
            RuleFor(v => v.FieldKey).NotEmpty().MaximumLength(200);
    }
}
