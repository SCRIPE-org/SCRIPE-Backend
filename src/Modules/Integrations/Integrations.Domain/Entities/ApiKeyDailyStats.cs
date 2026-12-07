using Core.Domain.Primitives;

namespace Integrations.Domain.Entities;

/// <summary>
/// Daily aggregated stats per API key. Retained for 90 days.
/// </summary>
public class ApiKeyDailyStats : Entity<Guid>
{
    public Guid ApiKeyId { get; set; }
    public virtual ApiKey ApiKey { get; set; } = default!;

    /// <summary>
    /// Denormalized owning tenant identifier mirrored from <see cref="ApiKey.TenantId"/>
    /// for direct B-tree indexed Row-Level Security enforcement.
    /// </summary>
    public Guid TenantId { get; set; }

    public DateOnly Date { get; set; }

    public long TotalHits { get; set; }
    public long SuccessHits { get; set; } // 2xx
    public long FailureHits { get; set; } // 4xx/5xx
    public double AvgResponseTimeMs { get; set; }
    public long PeakHitsInHour { get; set; } // Highest single-hour count (for burst detection)
}
