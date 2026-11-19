namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents relational database connectivity, latency, and provider health details.
/// </summary>
public sealed record DatabaseHealthDto
{
    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Healthy";

    /// <summary>Gets the measured round-trip latency in milliseconds.</summary>
    public double LatencyMs { get; init; }

    /// <summary>Gets the configured database provider name.</summary>
    public string Provider { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the dependency connection succeeded.</summary>
    public bool IsConnected { get; init; }
}
