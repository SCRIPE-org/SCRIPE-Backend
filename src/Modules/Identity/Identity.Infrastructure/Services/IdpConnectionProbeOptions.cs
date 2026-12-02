namespace Identity.Infrastructure.Services;

/// <summary>
/// Local-development switch for <see cref="IdpConnectionProbe"/>. Only honoured in the Development
/// environment (configuration key <c>Identity:IdpTestConnection:AllowPrivateNetworks</c>).
/// </summary>
/// <param name="AllowPrivateNetworks">Permit plain-HTTP and private/loopback targets (dev IdPs such as local Keycloak).</param>
public sealed record IdpConnectionProbeOptions(bool AllowPrivateNetworks);
