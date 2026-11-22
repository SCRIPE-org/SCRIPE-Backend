using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>Revokes a device registration (remote sign-out), by its encrypted ID.</summary>
public sealed record RevokeDeviceCommand(string DeviceRegistrationId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a device registration is revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["Devices:", "Admin:"];
}
