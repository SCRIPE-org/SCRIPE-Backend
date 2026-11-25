using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for DisableUser2FACommand.
/// </summary>
public sealed class DisableUser2FACommandValidator : AbstractValidator<DisableUser2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DisableUser2FACommandValidator"/> class.
    /// </summary>
    public DisableUser2FACommandValidator()
    {
        RuleFor(v => v.UserId).NotEmpty();
        RuleFor(v => v.Password).MaximumLength(200).When(v => v.Password != null);
        RuleFor(v => v.TwoFactorCode).MaximumLength(200).When(v => v.TwoFactorCode != null);
    }
}
