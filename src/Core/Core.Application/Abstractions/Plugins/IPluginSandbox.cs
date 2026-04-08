using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Creates a sandboxed DI scope for plugin execution.
/// Ensures tenant isolation — plugins cannot access other tenants' data.
/// </summary>
public interface IPluginSandbox
{
    /// <summary>
    /// Create a scoped service provider for a plugin execution context.
    /// The scope is limited to the tenant's data and permissions.
    /// </summary>
    IServiceScope CreateScope(Guid tenantId, Guid installedPluginId);

    /// <summary>
    /// Execute a plugin action within a sandboxed context.
    /// </summary>
    Task ExecuteInSandboxAsync(
        Guid tenantId,
        Guid installedPluginId,
        Func<IServiceProvider, Task> action,
        CancellationToken ct = default);

    /// <summary>
    /// Validate that a plugin's required permissions are available in the tenant context.
    /// </summary>
    Task<bool> ValidatePermissionsAsync(
        Guid tenantId,
        IReadOnlyList<string> requiredPermissions,
        CancellationToken ct = default);
}
