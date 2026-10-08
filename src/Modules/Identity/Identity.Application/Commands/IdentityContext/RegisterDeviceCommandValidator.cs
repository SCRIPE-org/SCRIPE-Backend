using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RegisterDeviceCommand.
/// </summary>
public sealed class RegisterDeviceCommandValidator : AbstractValidator<RegisterDeviceCommand>
{
    public RegisterDeviceCommandValidator()
    {
            RuleFor(v => v.DeviceIdentifier).NotEmpty();
            RuleFor(v => v.DeviceName).MaximumLength(200).When(v => v.DeviceName != null);
            RuleFor(v => v.Platform).MaximumLength(200).When(v => v.Platform != null);
            RuleFor(v => v.PushToken).MaximumLength(200).When(v => v.PushToken != null);
    }
}
