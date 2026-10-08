using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Disable2FACommandValidator.
/// </summary>
public sealed class Disable2FACommandValidator : AbstractValidator<Disable2FACommand>
{
    public Disable2FACommandValidator()
    {
            RuleFor(v => v.AdminId).NotEmpty();
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
        }
}
