using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Integrations.Domain.Entities;

/// <summary>
/// Per-request API key usage log. Ring-buffer: purged after 30 days by ApiKeyUsageLogCleanupJob.
/// </summary>
public class ApiKeyUsageLog : Entity<Guid>
{
    public Guid ApiKeyId { get; set; }
    public virtual ApiKey ApiKey { get; set; } = default!;

    [Required]
    [MaxLength(500)]
    public string Endpoint { get; set; } = string.Empty;   // e.g. "/api/v1/players"

    [Required]
    [MaxLength(10)]
    public string Method { get; set; } = string.Empty;     // GET, POST, PUT, DELETE

    public int StatusCode { get; set; }                    // 200, 201, 400, 401, 429, 500

    public int ResponseTimeMs { get; set; }                // Response duration in ms

    [MaxLength(50)]
    public string? IpAddress { get; set; }

    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
}
