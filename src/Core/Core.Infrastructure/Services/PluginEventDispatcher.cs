using Core.Application.Abstractions.Plugins;
using Core.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Dispatches domain events to installed plugins that subscribe to them.
/// Events are dispatched asynchronously in sandboxed contexts.
/// </summary>
public class PluginEventDispatcher
{
    private readonly IPluginRegistry _registry;
    private readonly IPluginSandbox _sandbox;
    private readonly ILogger<PluginEventDispatcher> _logger;

    public PluginEventDispatcher(
        IPluginRegistry registry,
        IPluginSandbox sandbox,
        ILogger<PluginEventDispatcher> logger)
    {
        _registry = registry;
        _sandbox = sandbox;
        _logger = logger;
    }

    /// <summary>
    /// Dispatch a domain event to all active plugins that subscribe to it.
    /// </summary>
    public async Task DispatchAsync(string eventType, string eventDataJson, Guid? tenantId, CancellationToken ct = default)
    {
        var plugins = await _registry.ListAsync(tenantId, ct);
        var subscribers = plugins.Where(p =>
            p.IsEnabled &&
            p.SubscribedEvents.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Any(e => e.Trim().Equals(eventType, StringComparison.OrdinalIgnoreCase))
        ).ToList();

        if (subscribers.Count == 0)
            return;

        _logger.LogInformation("Dispatching event {EventType} to {Count} plugin(s) in tenant {TenantId}",
            eventType, subscribers.Count, tenantId);

        var tasks = subscribers.Select(plugin => DispatchToPluginAsync(plugin, eventType, eventDataJson, ct));
        await Task.WhenAll(tasks);
    }

    private async Task DispatchToPluginAsync(InstalledPlugin plugin, string eventType, string eventDataJson, CancellationToken ct)
    {
        try
        {
            var config = await _registry.GetConfigurationAsync(plugin.Id, ct);

            await _sandbox.ExecuteInSandboxAsync(
                plugin.TenantId ?? Guid.Empty,
                plugin.Id,
                async sp =>
                {
                    // Resolve plugin lifecycle implementation if registered
                    var lifecycle = sp.GetService<IPluginLifecycle>();
                    if (lifecycle != null)
                    {
                        var context = new PluginContext
                        {
                            TenantId = plugin.TenantId ?? Guid.Empty,
                            InstalledPluginId = plugin.Id,
                            Configuration = config,
                            Services = sp,
                        };
                        await lifecycle.OnEventAsync(context, eventType, eventDataJson, ct);
                    }
                },
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to dispatch event {EventType} to plugin {PluginId}: {Message}",
                eventType, plugin.PluginId, ex.Message);

            // Update plugin health status
            plugin.LastError = ex.Message;
            plugin.LastHealthCheckAt = DateTime.UtcNow;
        }
    }
}
