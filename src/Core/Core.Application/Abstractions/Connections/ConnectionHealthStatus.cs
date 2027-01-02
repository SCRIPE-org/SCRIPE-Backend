namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Observed runtime health dimension of a connector connection per CON-DEC-06.
/// Passive health telemetry never overrides lifecycle or authorization authority.
/// </summary>
public enum ConnectionHealthStatus
{
    /// <summary>Health is unmeasured or past its freshness TTL.</summary>
    Unknown = 0,

    /// <summary>Recent probe or call succeeded within normal latency bounds.</summary>
    Healthy = 1,

    /// <summary>Transient errors or throttling observed; connection may still process traffic.</summary>
    Degraded = 2,

    /// <summary>Recent checks indicate provider outage or severe failure.</summary>
    Unavailable = 3,
}
