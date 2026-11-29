namespace Identity.Application.DTOs.IdentityContext;

/// <summary>
/// Represents a registered client device and its verification or revocation status.
/// </summary>
public sealed record DeviceRegistrationResponse(
    string Id,
    string DeviceIdentifier,
    string? DeviceName,
    string? Platform,
    DateTime RegisteredAt,
    DateTime LastSeenAt,
    bool IsRevoked
);
