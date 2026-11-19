namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents Redis cache connectivity, latency, and operating mode health details.
/// </summary>
public sealed record RedisHealthDto
{
    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Healthy";

    /// <summary>Gets the measured round-trip latency in milliseconds.</summary>
    public double LatencyMs { get; init; }

    /// <summary>Gets a value indicating whether the dependency connection succeeded.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Gets a value indicating whether the service is configured in the environment.</summary>
    public bool IsConfigured { get; init; }

    /// <summary>Gets the operating or context mode identifier.</summary>
    public string Mode { get; init; } = "Redis";
}
