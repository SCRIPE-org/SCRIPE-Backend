using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for RegisterTenantSelfServiceCommand.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandValidator : AbstractValidator<RegisterTenantSelfServiceCommand>
{
    public RegisterTenantSelfServiceCommandValidator()
    {
            // Specific rules were not generated
    }
}
