using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Central registry of all modules in the system.
/// Used by the gateway, health checks, and service discovery.
/// </summary>
public partial class ModuleRegistry
{
    private readonly Dictionary<string, ModuleInfo> _modules = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly ILogger<ModuleRegistry> _logger;

    public ModuleRegistry(ILogger<ModuleRegistry> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Register a module descriptor
    /// </summary>
    public void Register(IModuleDescriptor descriptor)
    {
        var info = new ModuleInfo(
            descriptor.ModuleName,
            descriptor.RoutePrefix,
            descriptor.Version
        );

        _modules[descriptor.ModuleName] = info;
        LogModuleRegistered(_logger, info.Name, info.Version, info.RoutePrefix);
    }

    /// <summary>
    /// Register a module by name and route prefix (for modules without IModuleDescriptor)
    /// </summary>
    public void Register(string name, string routePrefix, string version = "1.0")
    {
        _modules[name] = new ModuleInfo(name, routePrefix, version);
        LogModuleRegistered(_logger, name, version, routePrefix);
    }

    /// <summary>
    /// Get all registered modules
    /// </summary>
    public IReadOnlyCollection<ModuleInfo> GetAll() => _modules.Values.ToList().AsReadOnly();

    /// <summary>
    /// Get a specific module by name
    /// </summary>
    public ModuleInfo? Get(string name) => _modules.TryGetValue(name, out var info) ? info : null;

    /// <summary>
    /// Check if a module is registered
    /// </summary>
    public bool IsRegistered(string name) => _modules.ContainsKey(name);

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Module registered: {Module} v{Version} at {Route}"
    )]
    private static partial void LogModuleRegistered(
        ILogger logger,
        string module,
        string version,
        string route
    );

    #endregion
}

/// <summary>
/// Information about a registered module
/// </summary>
public record ModuleInfo(string Name, string RoutePrefix, string Version);
