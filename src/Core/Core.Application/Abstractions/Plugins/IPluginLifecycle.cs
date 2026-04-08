namespace Core.Application.Abstractions.Plugins;

/// <summary>
/// Lifecycle hooks called during plugin installation, enabling, disabling, and uninstallation.
/// Implementations run in a sandboxed tenant-scoped DI container.
/// </summary>
public interface IPluginLifecycle
{
    /// <summary>Plugin manifest providing metadata.</summary>
    IPluginManifest Manifest { get; }

    /// <summary>Called once when the plugin is first installed for a tenant.</summary>
    Task OnInstallAsync(PluginContext context, CancellationToken ct = default);

    /// <summary>Called when the plugin is enabled (after install or re-enable).</summary>
    Task OnEnableAsync(PluginContext context, CancellationToken ct = default);

    /// <summary>Called when the plugin is disabled by the admin.</summary>
    Task OnDisableAsync(PluginContext context, CancellationToken ct = default);

    /// <summary>Called when the plugin is uninstalled (cleanup resources).</summary>
    Task OnUninstallAsync(PluginContext context, CancellationToken ct = default);

    /// <summary>Called when a subscribed domain event occurs.</summary>
    Task OnEventAsync(PluginContext context, string eventType, string eventDataJson, CancellationToken ct = default);
}

/// <summary>
/// Context provided to plugin lifecycle hooks.
/// </summary>
public record PluginContext
{
    /// <summary>Tenant ID the plugin is running in.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Plugin installation ID.</summary>
    public Guid InstalledPluginId { get; init; }

    /// <summary>Plugin configuration key-value pairs.</summary>
    public IReadOnlyDictionary<string, string> Configuration { get; init; } = new Dictionary<string, string>();

    /// <summary>Service provider scoped to the tenant (sandboxed).</summary>
    public IServiceProvider Services { get; init; } = default!;
}
