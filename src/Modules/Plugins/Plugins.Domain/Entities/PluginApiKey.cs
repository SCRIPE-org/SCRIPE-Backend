using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

public class PluginApiKey : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string KeyHash { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
