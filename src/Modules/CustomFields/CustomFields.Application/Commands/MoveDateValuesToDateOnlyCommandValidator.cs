using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for MoveDateValuesToDateOnlyCommand.
/// </summary>
public sealed class MoveDateValuesToDateOnlyCommandValidator
    : AbstractValidator<MoveDateValuesToDateOnlyCommand>
{
    public MoveDateValuesToDateOnlyCommandValidator()
    {
        // Specific rules were not generated
    }
}
