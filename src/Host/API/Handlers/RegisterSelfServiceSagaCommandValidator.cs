using FluentValidation;

namespace API.Handlers;

/// <summary>
/// Validator for RegisterSelfServiceSagaCommandValidator.
/// </summary>
public sealed class RegisterSelfServiceSagaCommandValidator : AbstractValidator<RegisterSelfServiceSagaCommand>
{
    public RegisterSelfServiceSagaCommandValidator()
    {
        // No validation rules necessary for this internal or saga command
    }
}

