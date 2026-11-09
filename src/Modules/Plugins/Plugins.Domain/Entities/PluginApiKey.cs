using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Represents an API key issued to a plugin installation for authenticating
/// plugin-to-platform API calls. Stores the hashed key value, a human-readable
/// prefix for identification, activation status, and optional expiration.
/// </summary>
public class PluginApiKey : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }

    [Core.Domain.Abstractions.AuditRedacted]
    public string KeyHash { get; set; } = string.Empty;

    [Core.Domain.Abstractions.AuditRedacted]
    public string KeyPrefix { get; set; } = string.Empty;
    public new bool IsActive { get; set; } = true;
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
