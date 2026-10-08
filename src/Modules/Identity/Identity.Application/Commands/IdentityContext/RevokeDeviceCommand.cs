using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes a device registration (remote sign-out), by its encrypted ID.</summary>
/// <summary>
/// Represents the RevokeDeviceCommand type.
/// </summary>
public sealed record RevokeDeviceCommand(string DeviceRegistrationId) : ICommand;
