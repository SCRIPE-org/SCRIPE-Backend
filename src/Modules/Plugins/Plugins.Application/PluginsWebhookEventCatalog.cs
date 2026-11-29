using Core.Application.Abstractions;

namespace Plugins.Application;

/// <summary>
/// Registers all webhook event types emitted by the Plugins module.
/// Covers lifecycle events (installed, uninstalled, activated, deactivated, upgraded)
/// and health monitoring events (health_check_failed, health_check_recovered).
/// </summary>
internal sealed class PluginsWebhookEventCatalog : IWebhookEventCatalog
{
    public void Register(IWebhookEventRegistry registry)
    {
        registry.Register("plugins.installed", "Plugins Lifecycle", "Plugin installed by a tenant");
        registry.Register(
            "plugins.uninstalled",
            "Plugins Lifecycle",
            "Plugin uninstalled by a tenant"
        );
        registry.Register("plugins.activated", "Plugins Lifecycle", "Plugin activated");
        registry.Register("plugins.deactivated", "Plugins Lifecycle", "Plugin deactivated");
        registry.Register(
            "plugins.upgraded",
            "Plugins Lifecycle",
            "Plugin upgraded to a new version"
        );
        registry.Register(
            "plugins.health_check_failed",
            "Plugins Health",
            "Plugin health check failed"
        );
        registry.Register(
            "plugins.health_check_recovered",
            "Plugins Health",
            "Plugin health check recovered after failure"
        );
    }
}
