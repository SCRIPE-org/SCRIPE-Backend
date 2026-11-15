using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for RegisterUserCommand.
/// </summary>
public sealed class RegisterUserCommandValidator : AbstractValidator<RegisterUserCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterUserCommandValidator"/> class.
    /// </summary>
    public RegisterUserCommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Email).MaximumLength(200).When(v => v.Email != null);
        RuleFor(v => v.PhoneNumber).MaximumLength(200).When(v => v.PhoneNumber != null);
        RuleFor(v => v.TenantCode).NotEmpty().MaximumLength(200);
    }
}
