using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for RevealCustomFieldValueCommandValidator.
/// </summary>
public sealed class RevealCustomFieldValueCommandValidator : AbstractValidator<RevealCustomFieldValueCommand>
{
    public RevealCustomFieldValueCommandValidator()
    {
            RuleFor(v => v.EntityTypeKey).NotEmpty().MaximumLength(200);
            RuleFor(v => v.OwnerId).NotEmpty().MaximumLength(200);
            RuleFor(v => v.FieldKey).NotEmpty().MaximumLength(200);
        }
}
