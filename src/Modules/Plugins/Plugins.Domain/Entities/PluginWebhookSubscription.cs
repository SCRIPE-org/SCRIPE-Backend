using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

public class PluginWebhookSubscription : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string CallbackUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
