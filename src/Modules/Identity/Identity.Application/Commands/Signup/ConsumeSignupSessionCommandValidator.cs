using FluentValidation;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Validator for ConsumeSignupSessionCommand.
/// </summary>
public sealed class ConsumeSignupSessionCommandValidator : AbstractValidator<ConsumeSignupSessionCommand>
{
    public ConsumeSignupSessionCommandValidator()
    {
            RuleFor(v => v.SignupRef).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceInfo).MaximumLength(200).When(v => v.DeviceInfo != null);
            RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
