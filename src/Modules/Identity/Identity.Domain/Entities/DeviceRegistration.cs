using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Generic device/session registration for multi-device management and mobile push-token
/// storage (Flutter Coach App). Distinct from AdminPasskey (WebAuthn credential material) and
/// QrLoginSession (single QR handshake) — this tracks a logical device across its lifetime so
/// an admin/user can view and revoke "signed-in devices" and receive push notifications.
/// </summary>
public class DeviceRegistration : AuditableEntity<Guid>
{
    /// <summary>Owning admin (system/staff side). Mutually exclusive with UserId.</summary>
    public Guid? AdminId { get; set; }

    /// <summary>Owning user (client side). Mutually exclusive with AdminId.</summary>
    public Guid? UserId { get; set; }

    [Required]
    [AuditRedacted]
    [MaxLength(200)]
    public string DeviceIdentifier { get; set; } = null!;

    [AuditRedacted]
    [MaxLength(100)]
    public string? DeviceName { get; set; }

    [MaxLength(20)]
    public string? Platform { get; set; }

    [AuditRedacted]
    [MaxLength(1000)]
    public string? PushToken { get; set; }

    public DateTime RegisteredAt { get; set; }

    public DateTime LastSeenAt { get; set; }

    public bool IsRevoked { get; set; }

    public DateTime? RevokedAt { get; set; }

    // Navigation
    public virtual Admin? Admin { get; set; }
    public virtual User? User { get; set; }
}
