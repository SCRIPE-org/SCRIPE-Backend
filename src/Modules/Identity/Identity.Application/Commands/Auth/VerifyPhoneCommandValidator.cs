using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyPhoneCommandValidator.
/// </summary>
public sealed class VerifyPhoneCommandValidator : AbstractValidator<VerifyPhoneCommand>
{
    public VerifyPhoneCommandValidator()
    {
            RuleFor(v => v.PhoneNumber).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        }
}
