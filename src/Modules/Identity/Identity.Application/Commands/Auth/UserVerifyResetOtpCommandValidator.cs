using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UserVerifyResetOtpCommand.
/// </summary>
public sealed class UserVerifyResetOtpCommandValidator
    : AbstractValidator<UserVerifyResetOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserVerifyResetOtpCommandValidator"/> class.
    /// </summary>
    public UserVerifyResetOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Method)
            .Must(m =>
                string.Equals(m, "otp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "magic-link", StringComparison.OrdinalIgnoreCase)
            )
            .When(v => !string.IsNullOrWhiteSpace(v.Method))
            .WithMessage("Method must be 'otp' or 'magic-link'.");
    }
}
