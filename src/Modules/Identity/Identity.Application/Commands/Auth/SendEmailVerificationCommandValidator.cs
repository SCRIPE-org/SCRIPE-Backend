using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for SendEmailVerificationCommand.
/// </summary>
public sealed class SendEmailVerificationCommandValidator
    : AbstractValidator<SendEmailVerificationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SendEmailVerificationCommandValidator"/> class.
    /// </summary>
    public SendEmailVerificationCommandValidator()
    {
        RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
    }
}
