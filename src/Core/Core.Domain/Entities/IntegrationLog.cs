using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Immutable log entry for an integration sync operation.
/// Each time a connector sends/receives data, a log entry is created.
/// </summary>
public class IntegrationLog : AuditableEntity<Guid>
{
    /// <summary>
    /// The integration that generated this log entry.
    /// </summary>
    public Guid TenantIntegrationId { get; set; }

    /// <summary>
    /// Direction of data flow for this specific sync.
    /// </summary>
    public SyncDirection Direction { get; set; }

    /// <summary>
    /// Result status of the sync operation.
    /// </summary>
    public SyncStatus Status { get; set; }

    /// <summary>
    /// Domain event that triggered this sync (e.g., "AdminCreated").
    /// </summary>
    public string? TriggerEvent { get; set; }

    /// <summary>
    /// SHA-256 hash of the payload sent/received (for deduplication).
    /// </summary>
    public string? PayloadHash { get; set; }

    /// <summary>
    /// Size of the payload in bytes.
    /// </summary>
    public long? PayloadSizeBytes { get; set; }

    /// <summary>
    /// HTTP status code from the external system (null for non-HTTP connectors).
    /// </summary>
    public int? HttpStatusCode { get; set; }

    /// <summary>
    /// Duration of the sync operation in milliseconds.
    /// </summary>
    public int DurationMs { get; set; }

    /// <summary>
    /// Error message if the sync failed (null on success).
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual TenantIntegration TenantIntegration { get; set; } = default!;
}
