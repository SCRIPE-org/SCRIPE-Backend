using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for RegisterTenantSelfServiceCommand.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandValidator
    : AbstractValidator<RegisterTenantSelfServiceCommand>
{
    public RegisterTenantSelfServiceCommandValidator()
    {
        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage("EditionId is required for self-service signup.");
    }
}
