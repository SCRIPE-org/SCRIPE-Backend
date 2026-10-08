using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for BackfillFieldDefinitionsCommandValidator.
/// </summary>
public sealed class BackfillFieldDefinitionsCommandValidator : AbstractValidator<BackfillFieldDefinitionsCommand>
{
    public BackfillFieldDefinitionsCommandValidator()
    {
        // No properties to validate
    }
}
