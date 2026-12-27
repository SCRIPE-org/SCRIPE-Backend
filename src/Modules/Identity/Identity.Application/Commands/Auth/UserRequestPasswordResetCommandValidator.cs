using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for UserRequestPasswordResetCommand.
/// </summary>
public sealed class UserRequestPasswordResetCommandValidator
    : AbstractValidator<UserRequestPasswordResetCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UserRequestPasswordResetCommandValidator"/> class.
    /// </summary>
    public UserRequestPasswordResetCommandValidator()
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
