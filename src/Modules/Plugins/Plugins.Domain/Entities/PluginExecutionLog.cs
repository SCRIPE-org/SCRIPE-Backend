using Core.Domain.Primitives;

namespace Plugins.Domain.Entities;

public class PluginExecutionLog : Entity<Guid>
{
    public Guid PluginInstallationId { get; set; }
    public Guid TenantId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string HttpMethod { get; set; } = string.Empty;
    public int? HttpStatusCode { get; set; }
    public int DurationMs { get; set; }
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;

    public virtual PluginInstallation PluginInstallation { get; set; } = null!;
}
