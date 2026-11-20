using FluentValidation;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validator for RevokeDeviceCommand.
/// </summary>
public sealed class RevokeDeviceCommandValidator : AbstractValidator<RevokeDeviceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RevokeDeviceCommandValidator"/> class.
    /// </summary>
    public RevokeDeviceCommandValidator()
    {
        RuleFor(v => v.DeviceRegistrationId).NotEmpty();
    }
}
