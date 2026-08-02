using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Registers or updates a device for the calling admin/user (push token, platform, display name).
/// Idempotent on DeviceIdentifier — re-registering the same device updates its record.
/// </summary>
public sealed record RegisterDeviceCommand(
    string DeviceIdentifier,
    string? DeviceName,
    string? Platform,
    string? PushToken
) : ICommand<string>;
