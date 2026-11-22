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
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
    }
}
