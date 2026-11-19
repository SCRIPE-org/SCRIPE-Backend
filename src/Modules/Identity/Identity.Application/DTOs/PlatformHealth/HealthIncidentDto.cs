namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents a detected or active platform health incident affecting a service.
/// </summary>
public sealed record HealthIncidentDto
{
    /// <summary>Gets the unique identifier for the item.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets the incident headline title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets the name of the service impacted by the incident.</summary>
    public string AffectedService { get; init; } = string.Empty;

    /// <summary>Gets the incident severity level (Critical, Warning, or Info).</summary>
    public string Severity { get; init; } = "Warning"; // Critical, Warning, Info

    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Investigating"; // Investigating, Degraded, Resolved, Completed

    /// <summary>Gets the descriptive summary text.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets the operational impact summary of the incident.</summary>
    public string Impact { get; init; } = string.Empty;

    /// <summary>Gets the UTC timestamp when the incident was first detected.</summary>
    public DateTime DetectedAt { get; init; }

    /// <summary>Gets the UTC timestamp when the incident was resolved, if applicable.</summary>
    public DateTime? ResolvedAt { get; init; }
}
