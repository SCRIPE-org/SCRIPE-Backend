using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for ConsumeSignupSessionCommand.
/// </summary>
public sealed class ConsumeSignupSessionCommandValidator
    : AbstractValidator<ConsumeSignupSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConsumeSignupSessionCommandValidator"/> class.
    /// </summary>
    public ConsumeSignupSessionCommandValidator()
    {
        RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
