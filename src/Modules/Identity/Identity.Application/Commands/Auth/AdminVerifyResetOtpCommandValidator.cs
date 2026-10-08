using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminVerifyResetOtpCommandValidator.
/// </summary>
public sealed class AdminVerifyResetOtpCommandValidator : AbstractValidator<AdminVerifyResetOtpCommand>
{
    public AdminVerifyResetOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        }
}
