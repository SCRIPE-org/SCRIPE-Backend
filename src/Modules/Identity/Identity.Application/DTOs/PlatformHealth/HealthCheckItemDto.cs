namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents an individual health check execution result and diagnostic metadata.
/// </summary>
public sealed record HealthCheckItemDto
{
    /// <summary>Gets the display name or identifier of the item.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Healthy";

    /// <summary>Gets the descriptive summary text.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the check execution duration in milliseconds.</summary>
    public double DurationMs { get; init; }

    /// <summary>Gets the array of descriptive filter tags.</summary>
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>Gets additional key-value diagnostic metadata reported by the check.</summary>
    public IReadOnlyDictionary<string, string>? Data { get; init; }
}
