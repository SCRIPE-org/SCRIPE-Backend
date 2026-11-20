using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for AttachCheckoutToSignupSessionCommand.
/// </summary>
public sealed class AttachCheckoutToSignupSessionCommandValidator
    : AbstractValidator<AttachCheckoutToSignupSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AttachCheckoutToSignupSessionCommandValidator"/> class.
    /// </summary>
    public AttachCheckoutToSignupSessionCommandValidator()
    {
        RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
    }
}
