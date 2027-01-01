namespace Integrations.Domain.Services;

/// <summary>
/// Deterministic UTC quota-cycle window for an API key respecting <c>QuotaResetDay</c> (1..28).
/// Default reset day <c>1</c> aligns identically with calendar UTC month boundaries.
/// </summary>
public readonly record struct ApiKeyQuotaWindow(
    DateTime CycleStartUtc,
    DateTime CycleEndUtc,
    int ResetDay
)
{
    /// <summary>Resolves the active UTC quota cycle containing <paramref name="utcNow"/>.</summary>
    public static ApiKeyQuotaWindow Resolve(DateTime utcNow, int quotaResetDay)
    {
        var utc = utcNow.Kind switch
        {
            DateTimeKind.Utc => utcNow,
            DateTimeKind.Local => utcNow.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utcNow, DateTimeKind.Utc),
        };

        var resetDay = Math.Clamp(quotaResetDay, 1, 28);
        DateTime cycleStart;
        DateTime cycleEnd;

        if (utc.Day >= resetDay)
        {
            cycleStart = new DateTime(utc.Year, utc.Month, resetDay, 0, 0, 0, DateTimeKind.Utc);
            cycleEnd = cycleStart.AddMonths(1);
        }
        else
        {
            cycleEnd = new DateTime(utc.Year, utc.Month, resetDay, 0, 0, 0, DateTimeKind.Utc);
            cycleStart = cycleEnd.AddMonths(-1);
        }

        return new ApiKeyQuotaWindow(cycleStart, cycleEnd, resetDay);
    }

    /// <summary>Returns the canonical distributed cache key for the active cycle.</summary>
    public string CacheKey(Guid apiKeyId) =>
        $"quota:apikey:{apiKeyId:D}:cycle:{CycleStartUtc:yyyyMMdd}";

    /// <summary>Returns the canonical distributed cache key for the immediately preceding cycle.</summary>
    public string PreviousCycleCacheKey(Guid apiKeyId) =>
        $"quota:apikey:{apiKeyId:D}:cycle:{CycleStartUtc.AddMonths(-1):yyyyMMdd}";
}
