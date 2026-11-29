using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for RegisterTenantSelfServiceCommand.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandValidator
    : AbstractValidator<RegisterTenantSelfServiceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterTenantSelfServiceCommandValidator"/> class.
    /// </summary>
    public RegisterTenantSelfServiceCommandValidator()
    {
        RuleFor(x => x.EditionId)
            .NotEmpty()
            .WithMessage("EditionId is required for self-service signup.");
        RuleFor(x => x.Password)
            .NotEmpty()
            .MaximumLength(128);
    }
}
