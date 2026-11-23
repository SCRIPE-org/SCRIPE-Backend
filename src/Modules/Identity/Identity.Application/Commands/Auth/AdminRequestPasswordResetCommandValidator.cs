using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminRequestPasswordResetCommand.
/// </summary>
public sealed class AdminRequestPasswordResetCommandValidator
    : AbstractValidator<AdminRequestPasswordResetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminRequestPasswordResetCommandValidator"/> class.
    /// </summary>
    public AdminRequestPasswordResetCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Method)
            .Must(m =>
                string.Equals(m, "otp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(m, "magic-link", StringComparison.OrdinalIgnoreCase)
            )
            .When(v => !string.IsNullOrWhiteSpace(v.Method))
            .WithMessage("Method must be 'otp' or 'magic-link'.");
    }
}
