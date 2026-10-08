using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Defines utility methods and parameters for the Register User Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
            RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Email).MaximumLength(200);
            RuleFor(v => v.PhoneNumber).MaximumLength(200);
            RuleFor(v => v.TenantCode).NotEmpty().MaximumLength(200);
        }
}
