using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RegisterDeviceCommand.
/// </summary>
public sealed class RegisterDeviceCommandValidator : AbstractValidator<RegisterDeviceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterDeviceCommandValidator"/> class.
    /// </summary>
    public RegisterDeviceCommandValidator()
    {
        RuleFor(v => v.DeviceIdentifier).NotEmpty();
        RuleFor(v => v.DeviceName).MaximumLength(200).When(v => v.DeviceName != null);
        RuleFor(v => v.Platform).MaximumLength(200).When(v => v.Platform != null);
        RuleFor(v => v.PushToken).MaximumLength(200).When(v => v.PushToken != null);
    }
}
