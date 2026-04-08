using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Represents a third-party integration configured for a tenant.
/// Each integration connects to an external system via a typed connector.
/// </summary>
public class TenantIntegration : AuditableEntity<Guid>
{
    /// <summary>
    /// Human-readable name for this integration instance.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of connector (Slack, Teams, Zapier, etc.).
    /// </summary>
    public ConnectorType ConnectorType { get; set; }

    /// <summary>
    /// Connector configuration JSON (webhook URLs, API keys, OAuth tokens).
    /// Encrypted at rest using field encryption.
    /// </summary>
    public string ConfigJson { get; set; } = "{}";

    /// <summary>
    /// Whether this integration is currently active and processing events.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Bitfield of capabilities this specific integration instance supports.
    /// </summary>
    public ConnectorCapability Capabilities { get; set; } = ConnectorCapability.None;

    /// <summary>
    /// Direction of data flow for this integration.
    /// </summary>
    public SyncDirection Direction { get; set; } = SyncDirection.Outbound;

    /// <summary>
    /// Comma-separated list of events that trigger this integration.
    /// </summary>
    public string TriggerEvents { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp of the last successful synchronization.
    /// </summary>
    public DateTime? LastSyncAt { get; set; }

    /// <summary>
    /// Timestamp of the last error.
    /// </summary>
    public DateTime? LastErrorAt { get; set; }

    /// <summary>
    /// Last error message (null if healthy).
    /// </summary>
    public string? LastError { get; set; }

    /// <summary>
    /// Total successful sync count.
    /// </summary>
    public int SuccessCount { get; set; } = 0;

    /// <summary>
    /// Total failed sync count.
    /// </summary>
    public int FailureCount { get; set; } = 0;

    /// <summary>
    /// Tenant that owns this integration.
    /// </summary>
    public Guid? TenantId { get; set; }
}
