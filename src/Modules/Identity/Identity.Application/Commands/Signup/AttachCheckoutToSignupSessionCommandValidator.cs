using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for AttachCheckoutToSignupSessionCommand.
/// </summary>
public sealed class AttachCheckoutToSignupSessionCommandValidator : AbstractValidator<AttachCheckoutToSignupSessionCommand>
{
    public AttachCheckoutToSignupSessionCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
    }
}
