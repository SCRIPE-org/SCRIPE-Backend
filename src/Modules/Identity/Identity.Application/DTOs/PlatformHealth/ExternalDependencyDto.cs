namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents the connectivity status and latency of an external service dependency.
/// </summary>
public sealed record ExternalDependencyDto
{
    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the category grouping name.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Healthy";

    /// <summary>Gets the measured round-trip latency in milliseconds.</summary>
    public double LatencyMs { get; init; }

    /// <summary>Gets the descriptive summary text.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the UTC timestamp of the most recent health probe.</summary>
    public DateTime LastCheckedAt { get; init; }
}
