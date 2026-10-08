using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Defines utility methods and parameters for the User Login Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class UserLoginCommandValidator : AbstractValidator<UserLoginCommand>
{
    public UserLoginCommandValidator()
    {
            RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
            RuleFor(v => v.false).NotNull();
        }
}
