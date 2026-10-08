using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for SendPhoneVerificationCommandValidator.
/// </summary>
public sealed class SendPhoneVerificationCommandValidator : AbstractValidator<SendPhoneVerificationCommand>
{
    public SendPhoneVerificationCommandValidator()
    {
            RuleFor(v => v.PhoneNumber).NotEmpty().MaximumLength(200);
        }
}
