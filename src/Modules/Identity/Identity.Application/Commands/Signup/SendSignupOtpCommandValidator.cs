using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for SendSignupOtpCommand.
/// </summary>
public sealed class SendSignupOtpCommandValidator : AbstractValidator<SendSignupOtpCommand>
{
    public SendSignupOtpCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
