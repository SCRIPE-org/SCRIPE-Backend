using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Key-value data store entry scoped to a plugin installation and tenant.
/// Plugins use this to persist arbitrary JSON data organized by namespace and key.
/// Tracks the serialized size for quota enforcement.
/// </summary>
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
