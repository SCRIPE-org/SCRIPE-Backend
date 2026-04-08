namespace Core.Application.Abstractions;

/// <summary>
/// Device fingerprint service for session trust and anomaly detection.
///
/// Fingerprint components (client-side):
/// - User-Agent string
/// - Screen resolution
/// - Timezone offset
/// - Browser language
/// - Platform (OS)
/// - WebGL renderer (optional)
/// - Canvas hash (optional)
///
/// Server-side processing:
/// - SHA-256 hash of concatenated components
/// - Stored as DeviceSession entity
/// - Used for MFA bypass on trusted devices
/// </summary>
public interface IDeviceFingerprintService
{
    /// <summary>
    /// Generate a fingerprint hash from the provided components.
    /// </summary>
    string GenerateHash(DeviceFingerprintComponents components);

    /// <summary>
    /// Check if a device is trusted for a given actor.
    /// </summary>
    Task<bool> IsTrustedDeviceAsync(Guid actorId, bool isAdmin, string fingerprintHash, CancellationToken ct = default);

    /// <summary>
    /// Register a new device as trusted.
    /// </summary>
    Task TrustDeviceAsync(Guid actorId, bool isAdmin, Guid tenantId, DeviceFingerprintComponents components, CancellationToken ct = default);

    /// <summary>
    /// Revoke trust for a specific device.
    /// </summary>
    Task RevokeDeviceAsync(Guid sessionId, CancellationToken ct = default);

    /// <summary>
    /// Revoke all trusted devices for an actor.
    /// </summary>
    Task RevokeAllDevicesAsync(Guid actorId, bool isAdmin, CancellationToken ct = default);

    /// <summary>
    /// Record a device "seen" event (updates LastSeenAt, LastIpAddress, etc.).
    /// </summary>
    Task RecordActivityAsync(string fingerprintHash, string ipAddress, string? countryCode, string? city, CancellationToken ct = default);
}

/// <summary>
/// Client-provided device fingerprint components.
/// </summary>
public sealed record DeviceFingerprintComponents(
    string UserAgent,
    string? ScreenResolution,
    string? TimezoneOffset,
    string? BrowserLanguage,
    string? Platform,
    string? WebGlRenderer = null,
    string? CanvasHash = null
);
