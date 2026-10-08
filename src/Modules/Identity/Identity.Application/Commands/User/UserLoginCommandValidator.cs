using FluentValidation;

namespace Identity.Application.Commands.User;

/// <summary>
/// Validator for UserLoginCommand.
/// </summary>
public sealed class UserLoginCommandValidator : AbstractValidator<UserLoginCommand>
{
    public UserLoginCommandValidator()
    {
            RuleFor(v => v.Username).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200).When(v => v.DeviceInfo != null);
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
