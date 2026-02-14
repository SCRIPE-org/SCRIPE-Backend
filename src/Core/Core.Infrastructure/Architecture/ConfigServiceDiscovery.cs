using Core.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Config-based service discovery implementation.
/// <para>
/// Monolith: All modules are in-process, returns null for all lookups.
/// Microservice: Returns configured URLs from ServiceDiscovery:Services section.
/// </para>
/// </summary>
public class ConfigServiceDiscovery : IServiceDiscovery
{
    private readonly ArchitectureOptions _architecture;
    private readonly ServiceDiscoveryOptions _discovery;

    public ConfigServiceDiscovery(
        IOptions<ArchitectureOptions> architecture,
        IOptions<ServiceDiscoveryOptions> discovery
    )
    {
        _architecture = architecture.Value;
        _discovery = discovery.Value;
    }

    /// <inheritdoc />
    public string? GetServiceUrl(string moduleName)
    {
        // In monolith, everything is in-process — no URL needed
        if (_architecture.IsMonolith)
            return null;

        return _discovery.Services.TryGetValue(moduleName, out var url) ? url : null;
    }

    /// <inheritdoc />
    public bool IsRemote(string moduleName)
    {
        if (_architecture.IsMonolith)
            return false;

        return _discovery.Services.ContainsKey(moduleName);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetAllServices()
    {
        if (_architecture.IsMonolith)
            return new Dictionary<string, string>();

        return _discovery.Services.AsReadOnly();
    }
}
