using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for SendPhoneVerificationCommand.
/// </summary>
public sealed class SendPhoneVerificationCommandValidator
    : AbstractValidator<SendPhoneVerificationCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SendPhoneVerificationCommandValidator"/> class.
    /// </summary>
    public SendPhoneVerificationCommandValidator()
    {
        RuleFor(v => v.PhoneNumber).NotEmpty().MaximumLength(200);
    }
}
