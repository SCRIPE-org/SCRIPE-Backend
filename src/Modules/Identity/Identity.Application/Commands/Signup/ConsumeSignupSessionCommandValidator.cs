using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for ConsumeSignupSessionCommandValidator.
/// </summary>
public sealed class ConsumeSignupSessionCommandValidator : AbstractValidator<ConsumeSignupSessionCommand>
{
    public ConsumeSignupSessionCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200);
            RuleFor(v => v.IpAddress).MaximumLength(200);
        }
}
