namespace Core.Application.Abstractions.Integrations;

/// <summary>
/// Standardized integration event wrapper for cross-system communication.
/// </summary>
public record IntegrationEvent
{
    /// <summary>Unique event ID.</summary>
    public Guid Id { get; init; } = Guid.NewGuid();

    /// <summary>Event type identifier (e.g., "admin.created", "tenant.updated").</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Source system/module that raised the event.</summary>
    public string Source { get; init; } = "NEXORA";

    /// <summary>Event version for schema evolution.</summary>
    public string Version { get; init; } = "1.0";

    /// <summary>Event timestamp (UTC).</summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>Tenant context where the event occurred.</summary>
    public Guid? TenantId { get; init; }

    /// <summary>Actor who triggered the event.</summary>
    public Guid? ActorId { get; init; }

    /// <summary>JSON payload with event-specific data.</summary>
    public string DataJson { get; init; } = "{}";

    /// <summary>Correlation ID for tracing event chains.</summary>
    public string? CorrelationId { get; init; }
}
