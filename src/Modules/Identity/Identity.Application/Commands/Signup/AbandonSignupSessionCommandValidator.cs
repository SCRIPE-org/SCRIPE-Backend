using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for AbandonSignupSessionCommand.
/// </summary>
public sealed class AbandonSignupSessionCommandValidator
    : AbstractValidator<AbandonSignupSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AbandonSignupSessionCommandValidator"/> class.
    /// </summary>
    public AbandonSignupSessionCommandValidator()
    {
        RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
    }
}
