using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for ResetPasswordWithOtpCommandValidator.
/// </summary>
public sealed class ResetPasswordWithOtpCommandValidator : AbstractValidator<ResetPasswordWithOtpCommand>
{
    public ResetPasswordWithOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
        }
}
