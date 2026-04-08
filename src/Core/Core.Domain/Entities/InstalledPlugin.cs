using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Represents a plugin installed in the platform.
/// Plugins extend NEXORA through defined extension points.
/// Tenant-scoped: each tenant manages its own plugin installations.
/// </summary>
public class InstalledPlugin : AuditableEntity<Guid>
{
    /// <summary>
    /// Unique plugin identifier from the manifest (e.g., "nexora.slack-notifier").
    /// </summary>
    public string PluginId { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Semantic version (e.g., "1.2.0").
    /// </summary>
    public string Version { get; set; } = string.Empty;

    /// <summary>
    /// Plugin author or organization.
    /// </summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>
    /// Short description of what the plugin does.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Full plugin manifest as JSON (capabilities, permissions, config schema).
    /// </summary>
    public string ManifestJson { get; set; } = "{}";

    /// <summary>
    /// Current lifecycle status.
    /// </summary>
    public PluginStatus Status { get; set; } = PluginStatus.Installing;

    /// <summary>
    /// Whether the plugin is currently enabled and processing events.
    /// </summary>
    public bool IsEnabled { get; set; } = false;

    /// <summary>
    /// Comma-separated list of extension points this plugin hooks into.
    /// </summary>
    public string ExtensionPoints { get; set; } = string.Empty;

    /// <summary>
    /// Comma-separated list of domain events this plugin subscribes to.
    /// </summary>
    public string SubscribedEvents { get; set; } = string.Empty;

    /// <summary>
    /// Permissions required by this plugin (JSON array).
    /// </summary>
    public string RequiredPermissionsJson { get; set; } = "[]";

    /// <summary>
    /// Tenant that installed this plugin.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Icon URL for the plugin (displayed in marketplace/admin).
    /// </summary>
    public string? IconUrl { get; set; }

    /// <summary>
    /// Last time the plugin was healthchecked.
    /// </summary>
    public DateTime? LastHealthCheckAt { get; set; }

    /// <summary>
    /// Last error message from the plugin (null if healthy).
    /// </summary>
    public string? LastError { get; set; }
}
