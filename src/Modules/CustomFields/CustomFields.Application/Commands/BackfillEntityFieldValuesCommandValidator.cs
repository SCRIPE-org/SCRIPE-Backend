using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for BackfillEntityFieldValuesCommandValidator.
/// </summary>
public sealed class BackfillEntityFieldValuesCommandValidator : AbstractValidator<BackfillEntityFieldValuesCommand>
{
    public BackfillEntityFieldValuesCommandValidator()
    {
        // No properties to validate
    }
}
