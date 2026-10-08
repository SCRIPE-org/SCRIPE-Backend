using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for SendSignupOtpCommandValidator.
/// </summary>
public sealed class SendSignupOtpCommandValidator : AbstractValidator<SendSignupOtpCommand>
{
    public SendSignupOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        }
}
