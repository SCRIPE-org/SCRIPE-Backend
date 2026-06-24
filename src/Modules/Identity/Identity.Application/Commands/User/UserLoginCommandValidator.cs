using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Defines utility methods and parameters for the User Login Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class UserLoginCommandValidator : AbstractValidator<UserLoginCommand>
{
    public UserLoginCommandValidator()
    {
        RuleFor(x => x.Username).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}
