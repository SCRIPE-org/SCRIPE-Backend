using Core.Domain.Entities;

namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Registry for managing installed plugins — install, uninstall, enable, disable, query.
/// </summary>
public interface IPluginRegistry
{
    /// <summary>Install a plugin from its manifest JSON.</summary>
    Task<InstalledPlugin> InstallAsync(string manifestJson, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Uninstall a plugin by ID.</summary>
    Task UninstallAsync(Guid pluginId, CancellationToken ct = default);

    /// <summary>Enable a previously disabled plugin.</summary>
    Task EnableAsync(Guid pluginId, CancellationToken ct = default);

    /// <summary>Disable an active plugin.</summary>
    Task DisableAsync(Guid pluginId, CancellationToken ct = default);

    /// <summary>Get plugin by ID.</summary>
    Task<InstalledPlugin?> GetByIdAsync(Guid pluginId, CancellationToken ct = default);

    /// <summary>List all installed plugins for a tenant.</summary>
    Task<List<InstalledPlugin>> ListAsync(Guid? tenantId, CancellationToken ct = default);

    /// <summary>Update plugin configuration key-value pairs.</summary>
    Task UpdateConfigurationAsync(Guid pluginId, Dictionary<string, string> config, CancellationToken ct = default);

    /// <summary>Get all configuration for a plugin.</summary>
    Task<Dictionary<string, string>> GetConfigurationAsync(Guid pluginId, CancellationToken ct = default);
}
