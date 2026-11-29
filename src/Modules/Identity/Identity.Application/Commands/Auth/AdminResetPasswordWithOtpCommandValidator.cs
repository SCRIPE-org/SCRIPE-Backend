using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminResetPasswordWithOtpCommand.
/// </summary>
public sealed class AdminResetPasswordWithOtpCommandValidator
    : AbstractValidator<AdminResetPasswordWithOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminResetPasswordWithOtpCommandValidator"/> class.
    /// </summary>
    public AdminResetPasswordWithOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code)
            .NotEmpty()
            .When(v => string.IsNullOrWhiteSpace(v.ResetGrantToken))
            .WithMessage("Verification code or reset grant token is required.");
        RuleFor(v => v.Code).MaximumLength(200).When(v => v.Code != null);
        RuleFor(v => v.ResetGrantToken)
            .MaximumLength(200)
            .When(v => v.ResetGrantToken != null);
        RuleFor(v => v.Method)
            .Must(m =>
                string.Equals(m, "otp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "magic-link", StringComparison.OrdinalIgnoreCase)
            )
            .When(v => !string.IsNullOrWhiteSpace(v.Method))
            .WithMessage("Method must be 'otp' or 'magic-link'.");
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(128);
    }
}
