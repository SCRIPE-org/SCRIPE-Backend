using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// RefreshToken entity - PURE DATA CLASS.
/// </summary>
public class RefreshToken : AuditableEntity<Guid>
{
    /// <summary>Identifier of the end user that owns this token, if user-scoped.</summary>
    public Guid? CustomerAccountId { get; set; }

    /// <summary>Identifier of the administrator that owns this token, if admin-scoped.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors owning Admin/CustomerAccount TenantId; null for platform-level admins) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// If set, this token represents an impersonation session.
    /// Points to the admin who initiated the impersonation.
    /// Used by StopImpersonation to restore the original admin.
    /// </summary>
    public Guid? ImpersonatorAdminId { get; set; }

    /// <summary>Opaque cryptographic refresh token string (or hash).</summary>
    [Required]
    [AuditRedacted]
    [MaxLength(500)]
    public string Token { get; set; } = null!;

    /// <summary>UTC expiration timestamp of the refresh token (idle/sliding deadline).</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Immutable UTC maximum lifetime ceiling across sliding refresh rotations.
    /// Null on legacy rows minted prior to absolute-ceiling enforcement.
    /// </summary>
    public DateTime? AbsoluteExpiresAt { get; set; }

    /// <summary>UTC timestamp when the token was revoked, or null if active.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>Token that superseded this token during rotation.</summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? ReplacedByToken { get; set; }

    /// <summary>Human-readable reason recorded when the token was revoked.</summary>
    [MaxLength(200)]
    public string? RevokedReason { get; set; }

    /// <summary>Optional client-supplied session metadata is never an authentication prerequisite.</summary>
    public const int MaxDeviceInfoLength = 500;

    private string? _deviceInfo;

    /// <summary>Optional JSON or text describing the client device for session auditing.</summary>
    [AuditRedacted]
    [MaxLength(MaxDeviceInfoLength)]
    public string? DeviceInfo
    {
        get => _deviceInfo;
        // Preserve complete metadata (including JSON) or omit it; never persist truncated JSON.
        set => _deviceInfo = value is { Length: > MaxDeviceInfoLength } ? null : value;
    }

    /// <summary>IP address associated with token issuance or revocation.</summary>
    [AuditRedacted]
    [MaxLength(50)]
    public string? IpAddress { get; set; }

    /// <summary>Whether the user selected persistent sign-in for extended session lifetime.</summary>
    public bool StaySignedIn { get; set; }

    /// <summary>Indicates whether the refresh token has not been revoked and has not exceeded its rolling or absolute expiry.</summary>
    public new bool IsActive =>
        RevokedAt == null
        && ExpiresAt > DateTime.UtcNow
        && (!AbsoluteExpiresAt.HasValue || AbsoluteExpiresAt.Value > DateTime.UtcNow);

    /// <summary>Revokes the refresh token with an optional client IP and replacement token reference.</summary>
    public void Revoke(string reason, string? ipAddress = null, string? replacedByToken = null)
    {
        RevokedAt = DateTime.UtcNow;
        RevokedReason = reason;
        IpAddress = ipAddress;
        ReplacedByToken = replacedByToken;
    }

    // Navigation
    /// <summary>Navigation property to the owning end user, if any.</summary>
    public virtual CustomerAccount? CustomerAccount { get; set; }

    /// <summary>Navigation property to the owning administrator, if any.</summary>
    public virtual global::Identity.Domain.Entities.User? User { get; set; }
}
