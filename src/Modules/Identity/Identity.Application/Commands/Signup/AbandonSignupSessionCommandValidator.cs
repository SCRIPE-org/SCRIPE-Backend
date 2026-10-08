using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for AbandonSignupSessionCommandValidator.
/// </summary>
public sealed class AbandonSignupSessionCommandValidator : AbstractValidator<AbandonSignupSessionCommand>
{
    public AbandonSignupSessionCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
        }
}
