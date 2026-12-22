using System;
using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Personal Access Token (PAT) entity for individual developer / technical staff automation.
/// Operates under the personal identity and PBAC permissions of an administrator.
/// Plaintext tokens are never persisted — only the SHA-256 hash is stored.
/// </summary>
public class PersonalAccessToken : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>
    /// Admin who owns this personal access token.
    /// </summary>
    public Guid AdminId { get; set; }

    /// <summary>
    /// Navigation property to owning admin.
    /// </summary>
    public virtual global::Identity.Domain.Entities.User? Admin { get; set; }

    /// <summary>
    /// Tenant context under which the token operates (or null if platform-wide).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// User-assigned friendly label (e.g., "Enterprise BI Sync CLI", "ERP Payroll Connector").
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = null!;

    /// <summary>
    /// Optional operational description explaining what automation or integration uses this token.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// SHA-256 hash of the plaintext token secret (hex-encoded, 64 characters).
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(128)]
    public string TokenHash { get; set; } = null!;

    /// <summary>
    /// Unhashed token prefix for display and lookup identification (e.g., "scr_pat_live_8f3a9e").
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string TokenPrefix { get; set; } = null!;

    /// <summary>
    /// JSON serialized list of authorized permission scopes (e.g., ["identity:read", "crm:read"]).
    /// </summary>
    [MaxLength(2000)]
    public string ScopesJson { get; set; } = "[]";

    /// <summary>Optional JSON array of IP/CIDR allowlist entries binding this token's network usage.</summary>
    [MaxLength(2048)]
    public string? AllowedCidrsJson { get; set; }

    /// <summary>
    /// UTC expiration timestamp.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>
    /// UTC timestamp of last usage.
    /// </summary>
    public DateTime? LastUsedAtUtc { get; set; }

    /// <summary>
    /// UTC timestamp of revocation.
    /// </summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// Optional revocation reason (e.g. "Security incident", "User requested").
    /// </summary>
    [MaxLength(250)]
    public string? RevokedReason { get; set; }

    /// <summary>
    /// IP address from which token was last used.
    /// </summary>
    [MaxLength(50)]
    public string? LastUsedIp { get; set; }

    /// <summary>
    /// Whether this token has been explicitly revoked.
    /// </summary>
    public bool IsRevoked => RevokedAtUtc.HasValue;

    /// <summary>
    /// Whether this token has passed its expiration timestamp.
    /// </summary>
    public bool IsExpired => DateTime.UtcNow >= ExpiresAtUtc;

    /// <summary>
    /// Whether this token is currently active and usable.
    /// </summary>
    public new bool IsActive => !IsRevoked && !IsExpired && !IsDeleted;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
