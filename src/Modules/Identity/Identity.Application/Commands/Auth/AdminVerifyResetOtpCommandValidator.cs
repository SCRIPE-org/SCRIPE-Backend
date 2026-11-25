using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminVerifyResetOtpCommand.
/// </summary>
public sealed class AdminVerifyResetOtpCommandValidator
    : AbstractValidator<AdminVerifyResetOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminVerifyResetOtpCommandValidator"/> class.
    /// </summary>
    public AdminVerifyResetOtpCommandValidator()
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
