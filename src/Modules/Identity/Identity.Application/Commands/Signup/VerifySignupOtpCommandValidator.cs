using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for VerifySignupOtpCommandValidator.
/// </summary>
public sealed class VerifySignupOtpCommandValidator : AbstractValidator<VerifySignupOtpCommand>
{
    public VerifySignupOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        }
}
