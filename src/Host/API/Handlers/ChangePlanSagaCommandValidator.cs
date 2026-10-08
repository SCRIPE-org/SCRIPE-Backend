using FluentValidation;

namespace API.Handlers;

/// <summary>
/// Validator for ChangePlanSagaCommandValidator.
/// </summary>
public sealed class ChangePlanSagaCommandValidator : AbstractValidator<ChangePlanSagaCommand>
{
    public ChangePlanSagaCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

