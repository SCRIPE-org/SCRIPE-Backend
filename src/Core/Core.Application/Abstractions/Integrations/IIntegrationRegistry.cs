using Core.Domain.Enums;

namespace Core.Application.Abstractions.Integrations;

/// <summary>
/// Registry that discovers and resolves typed integration connectors.
/// </summary>
public interface IIntegrationRegistry
{
    /// <summary>Get all registered connector types.</summary>
    IReadOnlyList<IIntegrationConnector> GetAll();

    /// <summary>Get a specific connector by type.</summary>
    IIntegrationConnector? GetByType(ConnectorType type);

    /// <summary>Check if a connector type is supported.</summary>
    bool IsSupported(ConnectorType type);

    /// <summary>Get connector metadata for UI display (name, capabilities, config schema).</summary>
    IReadOnlyList<ConnectorInfo> GetConnectorInfos();
}

/// <summary>
/// Metadata about a connector for UI display.
/// </summary>
public record ConnectorInfo
{
    public ConnectorType Type { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public ConnectorCapability Capabilities { get; init; }
    public string? IconUrl { get; init; }
    public string? Description { get; init; }
    public string? ConfigSchemaJson { get; init; }
}
