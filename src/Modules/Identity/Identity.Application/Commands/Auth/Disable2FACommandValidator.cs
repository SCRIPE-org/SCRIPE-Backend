using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for Disable2FACommand.
/// </summary>
public sealed class Disable2FACommandValidator : AbstractValidator<Disable2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Disable2FACommandValidator"/> class.
    /// </summary>
    public Disable2FACommandValidator()
    {
        RuleFor(v => v.AdminId).NotEmpty();
        RuleFor(v => v.Password).MaximumLength(200).When(v => v.Password != null);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}
