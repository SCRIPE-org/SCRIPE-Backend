using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UserLoginCommand.
/// </summary>
public sealed class UserLoginCommandValidator : AbstractValidator<UserLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserLoginCommandValidator"/> class.
    /// </summary>
    public UserLoginCommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
