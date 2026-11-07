namespace Core.Domain.Entities;

/// <summary>
/// Status lifecycle of a durable module idempotency receipt.
/// </summary>
public enum IdempotencyReceiptStatus : short
{
    /// <summary>
    /// Initial claim state indicating the operation is currently being executed.
    /// </summary>
    InProgress = 1,

    /// <summary>
    /// Terminal state indicating the operation completed successfully with an atomic business transaction.
    /// </summary>
    Completed = 2,

    /// <summary>
    /// Terminal state indicating the operation completed but the response contains non-replayable secrets or is oversized (>64KB).
    /// </summary>
    NonReplayable = 3,
}

/// <summary>
/// Pure domain POCO representing a durable, schema-isolated idempotency receipt.
/// Tracks in-progress claims, terminal snapshots, actor scoping, lease timeouts, and 30-day retention.
/// </summary>
public class ModuleIdempotencyReceipt
{
    /// <summary>
    /// Unique identifier of the receipt record.
    /// </summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Multi-tenant boundary. For tenantless commands (signup, public, guest),
    /// uses documented sentinel Guid.Empty (00000000-0000-0000-0000-000000000000)
    /// guaranteeing 100% identical compound unique index behavior across SQL Server, Oracle, and PostgreSQL.
    /// </summary>
    public Guid TenantId { get; set; } = Guid.Empty;

    /// <summary>
    /// Hash of authenticated user ID (sub), guest session token, or per-flow subject.
    /// Enforces cross-actor security isolation. MaxLength(64).
    /// </summary>
    public string ActorKey { get; set; } = string.Empty;

    /// <summary>
    /// Full operation identifier (normalized command type name, strictly &lt;= 128 characters).
    /// Bounded to 128 chars to guarantee SQL Server index key size stays at 528 bytes, well within
    /// both the legacy 900-byte and modern 1700-byte nonclustered index key limits. MaxLength(128).
    /// </summary>
    public string Operation { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 hash of the client-supplied Idempotency-Key. MaxLength(64).
    /// </summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>
    /// Canonical SHA-256 fingerprint hash of the request payload. MaxLength(64).
    /// </summary>
    public string PayloadHash { get; set; } = string.Empty;

    /// <summary>
    /// Current execution state (InProgress, Completed, or NonReplayable).
    /// </summary>
    public IdempotencyReceiptStatus Status { get; set; } = IdempotencyReceiptStatus.InProgress;

    /// <summary>
    /// Response payload snapshot optionally encrypted at rest using platform AES-GCM cipher.
    /// Provider-appropriate large text: nvarchar(max) on SQL Server, NCLOB on Oracle, text on PostgreSQL.
    /// NULL when Status == NonReplayable or payload > 64 KB.
    /// </summary>
    public string? SnapshotJson { get; set; }

    /// <summary>
    /// Indicates whether SnapshotJson is encrypted with AES-GCM.
    /// </summary>
    public bool IsEncrypted { get; set; }

    /// <summary>
    /// UTC timestamp when the initial claim was recorded.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// UTC timestamp when the operation reached Completed or NonReplayable status.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>
    /// Short-term lease expiration for InProgress claims (default 2 minutes).
    /// Prevents crashed worker claims from permanently blocking the idempotency key.
    /// </summary>
    public DateTime? LeaseExpiresAtUtc { get; set; }

    /// <summary>
    /// Long-term retention expiration timestamp for batch purge (default 30 days).
    /// Indexed via IX_idemp_rcpt_expires_at.
    /// </summary>
    public DateTime ExpiresAtUtc { get; set; }
}
