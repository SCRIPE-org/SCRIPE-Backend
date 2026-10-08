using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminResetPasswordWithOtpCommandValidator.
/// </summary>
public sealed class AdminResetPasswordWithOtpCommandValidator : AbstractValidator<AdminResetPasswordWithOtpCommand>
{
    public AdminResetPasswordWithOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NewPassword).NotEmpty().MaximumLength(200);
            RuleFor(v => v.null).NotNull();
        }
}
