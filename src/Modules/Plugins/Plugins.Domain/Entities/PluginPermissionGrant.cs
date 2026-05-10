using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

public class PluginPermissionGrant : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string Permission { get; set; } = string.Empty;
    public Guid GrantedByUserId { get; set; }

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
