using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

public class PluginDataStore : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string Namespace { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "{}";
    public long ValueSizeBytes { get; set; }

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
