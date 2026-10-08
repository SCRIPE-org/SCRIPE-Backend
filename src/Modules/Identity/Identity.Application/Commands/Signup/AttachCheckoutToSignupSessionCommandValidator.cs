using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for AttachCheckoutToSignupSessionCommandValidator.
/// </summary>
public sealed class AttachCheckoutToSignupSessionCommandValidator : AbstractValidator<AttachCheckoutToSignupSessionCommand>
{
    public AttachCheckoutToSignupSessionCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
            RuleFor(v => v.(cs_xxx).NotNull();
        }
}
