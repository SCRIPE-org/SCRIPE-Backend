using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for VerifySignupOtpCommand.
/// </summary>
public sealed class VerifySignupOtpCommandValidator : AbstractValidator<VerifySignupOtpCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifySignupOtpCommandValidator"/> class.
    /// </summary>
    public VerifySignupOtpCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
