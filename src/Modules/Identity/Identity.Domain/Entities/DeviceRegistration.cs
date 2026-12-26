using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Generic device/session registration for multi-device management and mobile push-token
/// storage (Flutter Coach App). Distinct from AdminPasskey (WebAuthn credential material) and
/// QrLoginSession (single QR handshake) — this tracks a logical device across its lifetime so
/// an user or customer account can view and revoke "signed-in devices" and receive push notifications.
/// </summary>
public class DeviceRegistration : AuditableEntity<Guid>
{
    /// <summary>Owning admin (system/staff side). Mutually exclusive with CustomerAccountId.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Owning user (client side). Mutually exclusive with AdminId.</summary>
    public Guid? CustomerAccountId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors owning Admin/CustomerAccount TenantId; null for platform-level admins) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Unique hardware or installation device identifier.</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string DeviceIdentifier { get; set; } = null!;

    /// <summary>Human-readable device label.</summary>
    [AuditRedacted]
    [MaxLength(100)]
    public string? DeviceName { get; set; }

    /// <summary>Client operating system platform (e.g. ios, android, web).</summary>
    [MaxLength(20)]
    public string? Platform { get; set; }

    /// <summary>Push notification delivery token associated with the device.</summary>
    [AuditRedacted]
    [MaxLength(1000)]
    public string? PushToken { get; set; }

    /// <summary>UTC timestamp when the device was initially registered.</summary>
    public DateTime RegisteredAt { get; set; }

    /// <summary>UTC timestamp when the device was last active.</summary>
    public DateTime LastSeenAt { get; set; }

    /// <summary>Whether access for this device has been revoked.</summary>
    public bool IsRevoked { get; set; }

    /// <summary>UTC timestamp when the device was revoked, if applicable.</summary>
    public DateTime? RevokedAt { get; set; }

    // Navigation
    /// <summary>Navigation property to the owning administrator, if admin-owned.</summary>
    public virtual global::Identity.Domain.Entities.User? User { get; set; }

    /// <summary>Navigation property to the owning end user, if user-owned.</summary>
    public virtual CustomerAccount? CustomerAccount { get; set; }
}
