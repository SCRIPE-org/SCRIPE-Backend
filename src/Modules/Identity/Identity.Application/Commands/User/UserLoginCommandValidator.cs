using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Defines the User Login Command Validator type in the Identity module.
/// </summary>
public sealed class UserLoginCommandValidator : AbstractValidator<UserLoginCommand>
{
    public UserLoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}
