using Core.Domain.Primitives;
using Plugins.Domain.Enums;

namespace Plugins.Domain.Entities;

public class PluginInstallation : AuditableEntity<Guid>
{
    public Guid PluginDefinitionId { get; set; }
    public Guid TenantId { get; set; }
    public Guid PluginVersionId { get; set; }
    public InstallationStatus Status { get; set; } = InstallationStatus.Installing;
    public string? SettingsJson { get; set; }
    public DateTime InstalledAt { get; set; }
    public Guid InstalledByUserId { get; set; }
    public DateTime? LastHealthCheckAt { get; set; }
    public bool HealthCheckPassing { get; set; } = true;
    /// <summary>Incremented on each consecutive health-check failure; reset to 0 on recovery.</summary>
    public int ConsecutiveHealthCheckFails { get; set; } = 0;

    public virtual PluginDefinition PluginDefinition { get; set; } = null!;
    public virtual PluginVersion PluginVersion { get; set; } = null!;
    public virtual ICollection<PluginPermissionGrant> PermissionGrants { get; set; } = [];
    public virtual ICollection<PluginDataStore> DataEntries { get; set; } = [];
}
