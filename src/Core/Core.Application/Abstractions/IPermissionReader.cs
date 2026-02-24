namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module read-only interface for retrieving permission metadata.
/// Defined in Core so Entitlements can query permissions without depending on Identity.
///
/// Identity.Infrastructure implements this interface.
/// </summary>
public interface IPermissionReader
{
    /// <summary>
    /// Get all permission IDs that belong to a specific module.
    /// Uses the Permission.RequiredModule field to filter.
    /// </summary>
    /// <param name="requiredModule">Module name (e.g., "Communication", "Identity")</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>List of permission IDs for the module</returns>
    Task<IReadOnlyList<Guid>> GetPermissionIdsByModuleAsync(
        string requiredModule,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get all permission IDs that belong to any of the specified modules.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetPermissionIdsByModulesAsync(
        IEnumerable<string> requiredModules,
        CancellationToken ct = default
    );
}
