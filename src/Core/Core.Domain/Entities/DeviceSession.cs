using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Trusted device session for device fingerprint management.
/// Links a device fingerprint to a user/admin with trust verification.
///
/// Used for:
/// - Device trust (skip MFA on trusted devices)
/// - Session anomaly detection (impossible travel, new device alerts)
/// - Active session listing and remote revocation
/// </summary>
public class DeviceSession : AuditableEntity<Guid>
{
    /// <summary>
    /// The admin or user who owns this session.
    /// </summary>
    public Guid ActorId { get; set; }

    /// <summary>
    /// Whether the actor is an admin (true) or user (false).
    /// </summary>
    public bool IsAdmin { get; set; }

    /// <summary>
    /// Tenant context for the session.
    /// </summary>
    public Guid TenantId { get; set; }

    /// <summary>
    /// SHA-256 hash of the device fingerprint components.
    /// Components: UserAgent + Screen Resolution + Timezone + Language + Platform.
    /// </summary>
    public string FingerprintHash { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable device name (e.g., "Chrome on Windows 11").
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// Browser/client identifier.
    /// </summary>
    public string? Browser { get; set; }

    /// <summary>
    /// Operating system identifier.
    /// </summary>
    public string? OperatingSystem { get; set; }

    /// <summary>
    /// Last known IP address used by this device.
    /// </summary>
    public string? LastIpAddress { get; set; }

    /// <summary>
    /// GeoIP country of last use.
    /// </summary>
    public string? LastCountryCode { get; set; }

    /// <summary>
    /// GeoIP city of last use.
    /// </summary>
    public string? LastCity { get; set; }

    /// <summary>
    /// Session status for lifecycle management.
    /// </summary>
    public DeviceSessionStatus Status { get; set; } = DeviceSessionStatus.Active;

    /// <summary>
    /// Whether this device has been explicitly trusted by the user (skip MFA).
    /// </summary>
    public bool IsTrusted { get; set; } = false;

    /// <summary>
    /// When the device was last seen (last request timestamp).
    /// </summary>
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this device trust expires (null = never, until manually revoked).
    /// </summary>
    public DateTime? TrustExpiresAt { get; set; }
}
