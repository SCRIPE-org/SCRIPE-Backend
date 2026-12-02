using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

/// <summary>
/// Immutable audit log entry recording a single plugin API execution.
/// Captures the HTTP method, endpoint, response status code, duration in milliseconds,
/// and success/failure status. Used for monitoring plugin health and debugging.
/// Inherits from Entity (not AuditableEntity) since logs are append-only.
/// </summary>
public class PluginExecutionLog : AuditableEntity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string HttpMethod { get; set; } = string.Empty;
    public int? HttpStatusCode { get; set; }
    public int DurationMs { get; set; }
    public bool IsSuccess { get; set; }

    [Core.Domain.Abstractions.AuditRedacted]
    public string? ErrorMessage { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
