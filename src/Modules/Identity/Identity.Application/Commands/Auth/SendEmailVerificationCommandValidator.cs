using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for SendEmailVerificationCommandValidator.
/// </summary>
public sealed class SendEmailVerificationCommandValidator : AbstractValidator<SendEmailVerificationCommand>
{
    public SendEmailVerificationCommandValidator()
    {
            RuleFor(v => v.Email).NotEmpty().MaximumLength(200);
        }
}
