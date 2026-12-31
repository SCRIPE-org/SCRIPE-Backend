using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Integrations.Domain.Entities;

/// <summary>
/// Scoped API keys for machine-to-machine integrations.
/// Key values are securely hashed before database storage following OWASP guidelines.
/// </summary>
public class ApiKey : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [AuditRedacted]
    [MaxLength(10)]
    public string Prefix { get; set; } = string.Empty;

    [Required]
    [AuditRedacted]
    [MaxLength(100)]
    public string KeyHash { get; set; } = string.Empty;

    [Required]
    public string Scopes { get; set; } = string.Empty; // Comma-separated permissions

    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public Guid TenantId { get; set; }

    // --- Rate Limiting ---
    public int? RateLimitPerMinute { get; set; } // null = use platform default (100)
    public int? BurstAllowancePercent { get; set; } // % above limit allowed in short bursts

    // --- Quota ---
    public int? MonthlyQuota { get; set; } // null = unlimited
    public int QuotaResetDay { get; set; } = 1; // Day of month (1-28) to reset quota
    public int AlertThresholdPercent { get; set; } = 80; // Email when usage hits X%

    // --- Usage Counters (updated async by StatsAggregatorJob) ---
    public long TotalHits { get; set; } = 0;
    public long TotalSuccessHits { get; set; } = 0; // 2xx responses
    public long TotalFailureHits { get; set; } = 0; // 4xx/5xx responses
    public DateTime? LastUsedAt { get; set; }

    [MaxLength(50)]
    public string? LastUsedFromIp { get; set; }

    // --- Environment & Presentation Metadata ---
    /// <summary>
    /// Host environment bound at issuance time. Defaults to <see cref="ApiKeyEnvironment.Production"/>
    /// for backward compatibility and is immutable after creation.
    /// </summary>
    public ApiKeyEnvironment Environment { get; set; } = ApiKeyEnvironment.Production;

    [MaxLength(50)]
    public string? UseCase { get; set; }

    [MaxLength(50)]
    public string? IconKey { get; set; }

    [MaxLength(32)]
    public string? IconColor { get; set; }

    // --- Operational Steward & Notification Preferences ---
    /// <summary>
    /// Optional operational steward / alert contact. Runtime execution authority always stays
    /// bound strictly to immutable <see cref="AuditableEntity{TId}.CreatedBy"/>.
    /// </summary>
    public Guid? OwnerUserId { get; set; }

    public bool NotifyOnExpiry { get; set; } = true;
    public bool NotifyOnUnusualActivity { get; set; }

    // --- Security ---
    [AuditRedacted]
    public string? IpWhitelist { get; set; } // Comma-separated IPs/CIDRs; null = allow all

    /// <summary>
    /// Optional comma-separated list of canonical absolute browser origins enforced on requests.
    /// Null disables origin checks for server-to-server keys.
    /// </summary>
    [AuditRedacted]
    [MaxLength(2000)]
    public string? AllowedOrigins { get; set; }

    // --- Computed ---
    public bool IsExpired => IsExpiredAt(DateTime.UtcNow);

    /// <summary>The credential is usable only before its UTC deadline, if one was set.</summary>
    public bool IsExpiredAt(DateTime utcNow) => ExpiresAt.HasValue && ExpiresAt.Value <= utcNow;
    public bool IsRevoked => RevokedAt.HasValue;

    /// <summary>
    /// Computed usability status: not revoked and not expired. This is intentionally a
    /// distinct member from the inherited <see cref="Entity{TId}.IsActive"/> stored column
    /// (a generic, settable, default-true flag) rather than a <c>new</c> shadow of it — the
    /// two have genuinely different semantics (computed revoke/expiry status vs. a plain
    /// persisted flag), and shadowing via `new` previously meant any caller holding an
    /// `Entity&lt;Guid&gt;`/`ISoftDeletable`-typed reference would see the wrong (always-true)
    /// value while `ApiKey`-typed callers saw this computed one. Renamed instead of removing
    /// the shadow, per the Integrations module audit's explicit guidance, since the distinct
    /// semantics ARE the genuine reason to keep them separate.
    /// </summary>
    public bool IsCurrentlyActive => !IsRevoked && !IsExpired;

    // --- Navigation ---
    public virtual ICollection<ApiKeyUsageLog> UsageLogs { get; set; } = new List<ApiKeyUsageLog>();
    public virtual ICollection<ApiKeyDailyStats> DailyStats { get; set; } =
        new List<ApiKeyDailyStats>();
    public virtual ICollection<ApiKeyScopeChangeLog> ScopeChangeLogs { get; set; } =
        new List<ApiKeyScopeChangeLog>();
}
