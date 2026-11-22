using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for VerifyPhoneCommand.
/// </summary>
public sealed class VerifyPhoneCommandValidator : AbstractValidator<VerifyPhoneCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyPhoneCommandValidator"/> class.
    /// </summary>
    public VerifyPhoneCommandValidator()
    {
        RuleFor(v => v.PhoneNumber).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
    }
}
