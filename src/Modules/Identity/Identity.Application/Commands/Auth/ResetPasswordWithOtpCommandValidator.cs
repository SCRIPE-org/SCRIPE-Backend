using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ResetPasswordWithOtpCommand.
/// </summary>
public sealed class ResetPasswordWithOtpCommandValidator
    : AbstractValidator<ResetPasswordWithOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ResetPasswordWithOtpCommandValidator"/> class.
    /// </summary>
    public ResetPasswordWithOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(128);
    }
}
