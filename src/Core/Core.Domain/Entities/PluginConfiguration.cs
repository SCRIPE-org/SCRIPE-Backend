using Core.Domain.Primitives;

namespace Core.Domain.Entities;

/// <summary>
/// Per-tenant key-value configuration for an installed plugin.
/// Config values are encrypted at rest using field encryption.
/// </summary>
public class PluginConfiguration : AuditableEntity<Guid>
{
    /// <summary>
    /// The installed plugin this config belongs to.
    /// </summary>
    public Guid InstalledPluginId { get; set; }

    /// <summary>
    /// Configuration key (e.g., "slack.webhook_url", "api_key").
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Configuration value (encrypted for sensitive keys).
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Whether this value should be treated as a secret (masked in UI, encrypted at rest).
    /// </summary>
    public bool IsSecret { get; set; } = false;

    /// <summary>
    /// Display label for the configuration field (from manifest).
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Description of what this config key controls.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Tenant context.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual InstalledPlugin InstalledPlugin { get; set; } = default!;
}
