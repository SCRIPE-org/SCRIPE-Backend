using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for <see cref="Verify2FACommand"/>.
/// Supports both password-authenticated 2FA (<c>Identifier</c> + <c>Password</c>) and passwordless
/// pending-ticket 2FA (<c>TwoFactorPendingToken</c>, mutually exclusive with <c>Password</c>).
/// </summary>
public sealed class Verify2FACommandValidator : AbstractValidator<Verify2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Verify2FACommandValidator"/> class.
    /// </summary>
    public Verify2FACommandValidator()
    {
        RuleFor(v => v.TwoFactorCode).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).MaximumLength(200);
        RuleFor(v => v.TwoFactorPendingToken).MaximumLength(200);
        RuleFor(v => v.ReturnOrigin).MaximumLength(2000).When(v => v.ReturnOrigin is not null);
        RuleFor(v => v.ReturnPath).MaximumLength(2000).When(v => v.ReturnPath is not null);

        When(
            v => string.IsNullOrWhiteSpace(v.TwoFactorPendingToken),
            () =>
            {
                RuleFor(v => v.Identifier).NotEmpty();
                RuleFor(v => v.Password).NotEmpty();
                RuleFor(v => v.ReturnOrigin)
                    .Empty()
                    .WithMessage("ReturnOrigin requires TwoFactorPendingToken.");
                RuleFor(v => v.ReturnPath)
                    .Empty()
                    .WithMessage("ReturnPath requires TwoFactorPendingToken.");
            }
        );

        When(
            v => !string.IsNullOrWhiteSpace(v.TwoFactorPendingToken),
            () =>
            {
                RuleFor(v => v.Password)
                    .Empty()
                    .WithMessage("Password and TwoFactorPendingToken are mutually exclusive.");
            }
        );
    }
}
