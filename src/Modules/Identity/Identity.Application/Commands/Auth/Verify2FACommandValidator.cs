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

        When(
            v => string.IsNullOrWhiteSpace(v.TwoFactorPendingToken),
            () =>
            {
                RuleFor(v => v.Identifier).NotEmpty();
                RuleFor(v => v.Password).NotEmpty();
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
