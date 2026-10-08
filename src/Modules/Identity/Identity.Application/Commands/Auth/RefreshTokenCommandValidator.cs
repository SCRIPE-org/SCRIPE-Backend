using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for RefreshTokenCommandValidator.
/// </summary>
public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
            RuleFor(v => v.RefreshToken).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
