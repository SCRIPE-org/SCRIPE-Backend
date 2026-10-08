using FluentValidation;

namespace CustomFields.Application.Commands;

/// <summary>
/// Validator for MoveDateValuesToDateOnlyCommandValidator.
/// </summary>
public sealed class MoveDateValuesToDateOnlyCommandValidator : AbstractValidator<MoveDateValuesToDateOnlyCommand>
{
    public MoveDateValuesToDateOnlyCommandValidator()
    {
        // No properties to validate
    }
}
