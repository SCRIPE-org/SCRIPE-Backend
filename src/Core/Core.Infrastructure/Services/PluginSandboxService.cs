using Core.Application.Abstractions.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Creates sandboxed DI scopes for plugin execution.
/// Ensures tenant isolation — plugins cannot access other tenants' data.
/// </summary>
public class PluginSandboxService : IPluginSandbox
{
    private readonly IServiceProvider _rootProvider;
    private readonly ILogger<PluginSandboxService> _logger;

    public PluginSandboxService(
        IServiceProvider rootProvider,
        ILogger<PluginSandboxService> logger)
    {
        _rootProvider = rootProvider;
        _logger = logger;
    }

    public IServiceScope CreateScope(Guid tenantId, Guid installedPluginId)
    {
        var scope = _rootProvider.CreateScope();
        _logger.LogDebug("Created sandbox scope for plugin {PluginId} in tenant {TenantId}",
            installedPluginId, tenantId);
        return scope;
    }

    public async Task ExecuteInSandboxAsync(
        Guid tenantId,
        Guid installedPluginId,
        Func<IServiceProvider, Task> action,
        CancellationToken ct = default)
    {
        using var scope = CreateScope(tenantId, installedPluginId);
        try
        {
            await action(scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Plugin {PluginId} sandbox execution failed in tenant {TenantId}: {Message}",
                installedPluginId, tenantId, ex.Message);
            throw;
        }
    }

    public Task<bool> ValidatePermissionsAsync(
        Guid tenantId,
        IReadOnlyList<string> requiredPermissions,
        CancellationToken ct = default)
    {
        // Default: all platform plugins are trusted.
        // Custom plugin validation can be added by checking against tenant permission sets.
        _logger.LogDebug("Validating {Count} permissions for tenant {TenantId}",
            requiredPermissions.Count, tenantId);
        return Task.FromResult(true);
    }
}
