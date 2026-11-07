using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes a device registration (remote sign-out), by its encrypted ID.</summary>
/// <summary>
/// Represents the RevokeDeviceCommand type.
/// </summary>
public sealed record RevokeDeviceCommand(string DeviceRegistrationId) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
