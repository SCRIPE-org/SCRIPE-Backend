using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Records an explicit permission grant to a plugin installation within a tenant.
/// Each grant authorizes the plugin to access a specific platform capability
/// (e.g., "users.read", "invoices.create"). Tracks which operational user approved the grant.
/// </summary>
public class PluginPermissionGrant : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string Permission { get; set; } = string.Empty;
    public Guid GrantedByUserId { get; set; }

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
