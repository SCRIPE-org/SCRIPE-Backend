using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// RefreshToken entity - PURE DATA CLASS.
/// </summary>
public class RefreshToken : AuditableEntity<Guid>
{
    public Guid? UserId { get; set; }
    public Guid? AdminId { get; set; }

    /// <summary>
    /// If set, this token represents an impersonation session.
    /// Points to the admin who initiated the impersonation.
    /// Used by StopImpersonation to restore the original admin.
    /// </summary>
    public Guid? ImpersonatorAdminId { get; set; }

    [Required]
    [AuditRedacted]
    [MaxLength(500)]
    public string Token { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    [AuditRedacted]
    [MaxLength(500)]
    public string? ReplacedByToken { get; set; }

    [MaxLength(200)]
    public string? RevokedReason { get; set; }

    /// <summary>Optional client-supplied session metadata is never an authentication prerequisite.</summary>
    public const int MaxDeviceInfoLength = 500;

    private string? _deviceInfo;

    [AuditRedacted]
    [MaxLength(MaxDeviceInfoLength)]
    public string? DeviceInfo
    {
        get => _deviceInfo;
        // Preserve complete metadata (including JSON) or omit it; never persist truncated JSON.
        set => _deviceInfo = value is { Length: > MaxDeviceInfoLength } ? null : value;
    }

    [AuditRedacted]
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    public bool StaySignedIn { get; set; }

    public new bool IsActive => RevokedAt == null && ExpiresAt > DateTime.UtcNow;

    public void Revoke(string reason, string? ipAddress = null, string? replacedByToken = null)
    {
        RevokedAt = DateTime.UtcNow;
        RevokedReason = reason;
        IpAddress = ipAddress;
        ReplacedByToken = replacedByToken;
    }

    // Navigation
    public virtual User? User { get; set; }
    public virtual Admin? Admin { get; set; }
}
