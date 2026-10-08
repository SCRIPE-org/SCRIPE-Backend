using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeDeviceCommand.
/// </summary>
public sealed class RevokeDeviceCommandValidator : AbstractValidator<RevokeDeviceCommand>
{
    public RevokeDeviceCommandValidator()
    {
            RuleFor(v => v.DeviceRegistrationId).NotEmpty();
    }
}
