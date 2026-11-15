using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for SendSignupOtpCommand.
/// </summary>
public sealed class SendSignupOtpCommandValidator : AbstractValidator<SendSignupOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SendSignupOtpCommandValidator"/> class.
    /// </summary>
    public SendSignupOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
