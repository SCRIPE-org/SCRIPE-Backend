using Core.Application.Abstractions.Integrations;
using Core.Domain.Enums;

namespace Core.Infrastructure.Integrations;

/// <summary>
/// Default integration registry that auto-discovers all IIntegrationConnector implementations.
/// </summary>
public class IntegrationRegistryService : IIntegrationRegistry
{
    private readonly IReadOnlyList<IIntegrationConnector> _connectors;

    public IntegrationRegistryService(IEnumerable<IIntegrationConnector> connectors)
    {
        _connectors = connectors.ToList().AsReadOnly();
    }

    public IReadOnlyList<IIntegrationConnector> GetAll() => _connectors;

    public IIntegrationConnector? GetByType(ConnectorType type) =>
        _connectors.FirstOrDefault(c => c.Type == type);

    public bool IsSupported(ConnectorType type) =>
        _connectors.Any(c => c.Type == type);

    public IReadOnlyList<ConnectorInfo> GetConnectorInfos() =>
        _connectors.Select(c => new ConnectorInfo
        {
            Type = c.Type,
            DisplayName = c.DisplayName,
            Capabilities = c.Capabilities,
        }).ToList().AsReadOnly();
}
