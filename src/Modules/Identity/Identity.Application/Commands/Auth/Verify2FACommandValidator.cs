using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Verify2FACommand.
/// </summary>
public sealed class Verify2FACommandValidator : AbstractValidator<Verify2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Verify2FACommandValidator"/> class.
    /// </summary>
    public Verify2FACommandValidator()
    {
        RuleFor(v => v.Identifier).NotEmpty();
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
    }
}
