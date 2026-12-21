using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for <see cref="VerifyCustomerAccount2FACommand"/>.
/// Supports password-authenticated 2FA (<c>Username</c> + <c>Password</c>) and passwordless
/// pending-ticket 2FA (<c>TwoFactorPendingToken</c>, mutually exclusive with <c>Password</c>).
/// </summary>
public sealed class VerifyCustomerAccount2FACommandValidator
    : AbstractValidator<VerifyCustomerAccount2FACommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyCustomerAccount2FACommandValidator"/> class.
    /// </summary>
    public VerifyCustomerAccount2FACommandValidator()
    {
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Password).MaximumLength(200);
        RuleFor(v => v.TwoFactorPendingToken).MaximumLength(200);
        RuleFor(v => v.Username).MaximumLength(200).When(v => v.Username is not null);
        RuleFor(v => v.ReturnOrigin).MaximumLength(2000).When(v => v.ReturnOrigin is not null);
        RuleFor(v => v.ReturnPath).MaximumLength(2000).When(v => v.ReturnPath is not null);

        When(
            v => string.IsNullOrWhiteSpace(v.TwoFactorPendingToken),
            () =>
            {
                RuleFor(v => v.Username).NotEmpty();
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
