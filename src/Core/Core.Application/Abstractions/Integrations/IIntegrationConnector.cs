using Core.Domain.Enums;

namespace Core.Application.Abstractions.Integrations;

/// <summary>
/// Contract for a typed integration connector.
/// Each connector handles communication with a specific external system.
/// </summary>
public interface IIntegrationConnector
{
    /// <summary>The connector type this implementation handles.</summary>
    ConnectorType Type { get; }

    /// <summary>Human-readable name of the connector.</summary>
    string DisplayName { get; }

    /// <summary>Capabilities this connector supports.</summary>
    ConnectorCapability Capabilities { get; }

    /// <summary>Test the connection with the provided configuration.</summary>
    Task<IntegrationTestResult> TestConnectionAsync(string configJson, CancellationToken ct = default);

    /// <summary>Send data to the external system.</summary>
    Task<IntegrationSendResult> SendAsync(string configJson, IntegrationPayload payload, CancellationToken ct = default);

    /// <summary>Validate the configuration JSON against the connector's schema.</summary>
    Task<IntegrationValidationResult> ValidateConfigAsync(string configJson, CancellationToken ct = default);
}

/// <summary>
/// Standardized payload sent through integration connectors.
/// </summary>
public record IntegrationPayload
{
    /// <summary>Event type that triggered the integration (e.g., "AdminCreated").</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Entity type involved (e.g., "Admin", "Tenant").</summary>
    public string EntityType { get; init; } = string.Empty;

    /// <summary>Entity ID that was affected.</summary>
    public Guid? EntityId { get; init; }

    /// <summary>JSON payload with event data.</summary>
    public string DataJson { get; init; } = "{}";

    /// <summary>Event timestamp (UTC).</summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>Tenant context.</summary>
    public Guid? TenantId { get; init; }
}

/// <summary>Result of testing a connector's connection.</summary>
public record IntegrationTestResult(bool Success, string? Message = null, int? HttpStatusCode = null);

/// <summary>Result of sending data through a connector.</summary>
public record IntegrationSendResult(bool Success, string? Message = null, int? HttpStatusCode = null, int DurationMs = 0);

/// <summary>Result of validating connector configuration.</summary>
public record IntegrationValidationResult(bool IsValid, IReadOnlyList<string> Errors);
