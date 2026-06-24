using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Defines utility methods and parameters for the Register User Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserCommandValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().MaximumLength(100)
            .Matches("^[a-zA-Z0-9_]+$");

        RuleFor(x => x.Password)
            .NotEmpty().MinimumLength(6);

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrEmpty(x.Email));

        RuleFor(x => x.TenantCode)
            .NotEmpty().MaximumLength(100).WithMessage("TenantCode is required.");
    }
}
