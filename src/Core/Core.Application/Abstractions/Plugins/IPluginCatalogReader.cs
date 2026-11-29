namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Core abstraction for reading plugin catalog data across module boundaries.
/// Used by the Marketplace module to fetch plugin details (via IDs) without depending
/// on the Plugins module's DbContext or entities directly.
/// </summary>
public interface IPluginCatalogReader
{
    /// <summary>
    /// Gets the core information for a specific plugin.
    /// </summary>
    Task<PluginCatalogInfo?> GetPluginInfoAsync(
        Guid pluginDefinitionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a batch of plugin information. Useful for avoiding N+1 queries in the Marketplace catalog.
    /// </summary>
    Task<IReadOnlyList<PluginCatalogInfo>> GetPluginInfoBatchAsync(
        IEnumerable<Guid> pluginDefinitionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets details for a specific plugin version.
    /// </summary>
    Task<PluginVersionInfo?> GetVersionInfoAsync(
        Guid pluginVersionId,
        CancellationToken ct = default
    );
}
