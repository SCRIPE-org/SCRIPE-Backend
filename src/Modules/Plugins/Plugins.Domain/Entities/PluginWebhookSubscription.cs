using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Represents a webhook subscription registered by a plugin installation.
/// When the specified event type fires in the platform, the system dispatches
/// an HTTP POST to the callback URL. Can be deactivated without deletion.
/// </summary>
public class PluginWebhookSubscription : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string CallbackUrl { get; set; } = string.Empty;
    public new bool IsActive { get; set; } = true;

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
