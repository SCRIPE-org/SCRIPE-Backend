using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeDeviceCommandValidator.
/// </summary>
public sealed class RevokeDeviceCommandValidator : AbstractValidator<RevokeDeviceCommand>
{
    public RevokeDeviceCommandValidator()
    {
            RuleFor(v => v.DeviceRegistrationId).NotEmpty().MaximumLength(200);
        }
}
