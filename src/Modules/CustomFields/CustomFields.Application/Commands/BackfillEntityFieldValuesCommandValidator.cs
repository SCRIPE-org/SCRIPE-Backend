using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for BackfillEntityFieldValuesCommand.
/// </summary>
public sealed class BackfillEntityFieldValuesCommandValidator
    : AbstractValidator<BackfillEntityFieldValuesCommand>
{
    public BackfillEntityFieldValuesCommandValidator()
    {
        // Specific rules were not generated
    }
}
