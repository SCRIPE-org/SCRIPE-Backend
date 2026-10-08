using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RegisterDeviceCommandValidator.
/// </summary>
public sealed class RegisterDeviceCommandValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceCommandValidator()
    {
            RuleFor(v => v.DeviceIdentifier).NotEmpty().MaximumLength(200);
            RuleFor(v => v.DeviceName).MaximumLength(200);
            RuleFor(v => v.Platform).MaximumLength(200);
            RuleFor(v => v.PushToken).MaximumLength(200);
        }
}
