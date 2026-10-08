using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Verify2FACommand.
/// </summary>
public sealed class Verify2FACommandValidator : AbstractValidator<Verify2FACommand>
{
    public Verify2FACommandValidator()
    {
            RuleFor(v => v.Identifier).NotEmpty();
            RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
            RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
    }
}
