using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Registers or updates a device for the calling user or customer account (push token, platform, display name).
/// Idempotent on DeviceIdentifier — re-registering the same device updates its record.
/// </summary>
public sealed record RegisterDeviceCommand(
    string DeviceIdentifier,
    string? DeviceName,
    string? Platform,
    string? PushToken
) : ICommand<string>, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a device registration is created or updated.</summary>
    public string[] CachePrefixesToInvalidate => ["Devices:", "Admin:"];
}
