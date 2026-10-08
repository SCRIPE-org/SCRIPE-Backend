using Core.Application.Common;

namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Core abstraction for the Tier 2 Plugin isolated key-value data store.
/// This interface lives in Core.Application so that future phases (Workflow, Analytics, etc.)
/// can interact with plugin data without depending on the Plugins module directly.
/// </summary>
public interface IPluginDataStore
{
    /// <summary>Gets a single JSON value from the plugin's namespace.</summary>
    Task<Result<string?>> GetAsync(
        Guid installationId,
        string dataNamespace,
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates a JSON value in the plugin's namespace.
    /// Enforces per-installation data size quota via Plugins.DataStoreSizeBytes feature.
    /// </summary>
    Task<Result> SetAsync(
        Guid installationId,
        string dataNamespace,
        string key,
        string valueJson,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a specific key from the plugin's namespace.</summary>
    Task<Result> DeleteAsync(
        Guid installationId,
        string dataNamespace,
        string key,
        CancellationToken cancellationToken = default);

    /// <summary>Lists all entries in a plugin namespace.</summary>
    Task<Result<IReadOnlyList<PluginDataEntry>>> ListAsync(
        Guid installationId,
        string dataNamespace,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns total storage consumed (bytes) by a tenant across all its plugin installations.
    /// Used for quota enforcement at the tenant edition level.
    /// </summary>
    Task<Result<long>> GetTenantTotalSizeBytesAsync(
        Guid tenantId,
        CancellationToken ct = default);

    /// <summary>Removes all data belonging to an uninstalled plugin installation.</summary>
    Task<Result> PurgeInstallationDataAsync(
        Guid installationId,
        CancellationToken ct = default);
}

/// <summary>A single key-value entry in the plugin data store.</summary>
/// <summary>
/// Represents the PluginDataEntry type.
/// </summary>
public record PluginDataEntry(
    string Namespace,
    string Key,
    string ValueJson,
    long SizeBytes,
    DateTime UpdatedAt);
