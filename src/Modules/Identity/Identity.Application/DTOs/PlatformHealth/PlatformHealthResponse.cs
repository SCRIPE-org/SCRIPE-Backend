namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Response DTO containing overall platform health status, score, runtime vitals, and subsystem checks.
/// </summary>
public sealed record PlatformHealthResponse
{
    /// <summary>Gets the operational health status label.</summary>
    public string Status { get; init; } = "Healthy";

    /// <summary>Gets the UTC timestamp when the health snapshot was captured.</summary>
    public DateTime Timestamp { get; init; }

    /// <summary>Gets the aggregate platform health score from 0 to 100.</summary>
    public int HealthScore { get; init; } = 100;

    /// <summary>Gets the total number of executed health checks.</summary>
    public int TotalChecks { get; init; }

    /// <summary>Gets the number of health checks that reported a healthy state.</summary>
    public int HealthyChecks { get; init; }

    /// <summary>Gets the .NET process runtime and resource utilization vitals.</summary>
    public RuntimeVitalsDto Runtime { get; init; } = default!;

    /// <summary>Gets the health summary for database and Redis backing infrastructure.</summary>
    public InfrastructureHealthDto Infrastructure { get; init; } = default!;

    /// <summary>Gets the list of loaded platform module health statuses.</summary>
    public IReadOnlyList<ModuleHealthDto> Modules { get; init; } = Array.Empty<ModuleHealthDto>();

    /// <summary>Gets the detailed list of individual health check results.</summary>
    public IReadOnlyList<HealthCheckItemDto> Checks { get; init; } =
        Array.Empty<HealthCheckItemDto>();

    /// <summary>Gets the list of external third-party dependency health statuses.</summary>
    public IReadOnlyList<ExternalDependencyDto> ExternalDependencies { get; init; } =
        Array.Empty<ExternalDependencyDto>();

    /// <summary>Gets the list of recent or active platform health incidents.</summary>
    public IReadOnlyList<HealthIncidentDto> Incidents { get; init; } =
        Array.Empty<HealthIncidentDto>();
}
