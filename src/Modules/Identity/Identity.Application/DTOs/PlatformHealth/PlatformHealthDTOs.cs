namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents the PlatformHealthResponse type.
/// </summary>
public sealed record PlatformHealthResponse
{
    public string Status { get; init; } = "Healthy";
    public DateTime Timestamp { get; init; }
    public int HealthScore { get; init; } = 100;
    public int TotalChecks { get; init; }
    public int HealthyChecks { get; init; }
    public RuntimeVitalsDto Runtime { get; init; } = default!;
    public InfrastructureHealthDto Infrastructure { get; init; } = default!;
    public IReadOnlyList<ModuleHealthDto> Modules { get; init; } = Array.Empty<ModuleHealthDto>();
    public IReadOnlyList<HealthCheckItemDto> Checks { get; init; } =
        Array.Empty<HealthCheckItemDto>();
    public IReadOnlyList<ExternalDependencyDto> ExternalDependencies { get; init; } =
        Array.Empty<ExternalDependencyDto>();
    public IReadOnlyList<HealthIncidentDto> Incidents { get; init; } =
        Array.Empty<HealthIncidentDto>();
}

/// <summary>
/// Represents the HealthCheckItemDto type.
/// </summary>
public sealed record HealthCheckItemDto
{
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = "Healthy";
    public string Description { get; init; } = string.Empty;
    public double DurationMs { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    public IReadOnlyDictionary<string, string>? Data { get; init; }
}

/// <summary>
/// Represents the ExternalDependencyDto type.
/// </summary>
public sealed record ExternalDependencyDto
{
    public string Name { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Status { get; init; } = "Healthy";
    public double LatencyMs { get; init; }
    public string Description { get; init; } = string.Empty;
    public DateTime LastCheckedAt { get; init; }
}

/// <summary>
/// Represents the HealthIncidentDto type.
/// </summary>
public sealed record HealthIncidentDto
{
    public string Id { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string AffectedService { get; init; } = string.Empty;
    public string Severity { get; init; } = "Warning"; // Critical, Warning, Info
    public string Status { get; init; } = "Investigating"; // Investigating, Degraded, Resolved, Completed
    public string Description { get; init; } = string.Empty;
    public string Impact { get; init; } = string.Empty;
    public DateTime DetectedAt { get; init; }
    public DateTime? ResolvedAt { get; init; }
}

/// <summary>
/// Represents the RuntimeVitalsDto type.
/// </summary>
public sealed record RuntimeVitalsDto
{
    public DateTime ProcessStartTime { get; init; }
    public string Uptime { get; init; } = string.Empty;
    public double UptimeSeconds { get; init; }
    public long ManagedHeapBytes { get; init; }
    public string ManagedHeapFormatted { get; init; } = string.Empty;
    public long WorkingSetBytes { get; init; }
    public string WorkingSetFormatted { get; init; } = string.Empty;
    public int GcGen0Collections { get; init; }
    public int GcGen1Collections { get; init; }
    public int GcGen2Collections { get; init; }
    public int ThreadPoolAvailableWorkers { get; init; }
    public int ThreadPoolMaxWorkers { get; init; }
    public int ThreadPoolActiveWorkers { get; init; }
    public int ThreadPoolAvailableIo { get; init; }
    public int ThreadPoolMaxIo { get; init; }
    public string ClrVersion { get; init; } = string.Empty;
}

/// <summary>
/// Represents the InfrastructureHealthDto type.
/// </summary>
public sealed record InfrastructureHealthDto
{
    public DatabaseHealthDto Database { get; init; } = default!;
    public RedisHealthDto Redis { get; init; } = default!;
}

/// <summary>
/// Represents the DatabaseHealthDto type.
/// </summary>
public sealed record DatabaseHealthDto
{
    public string Status { get; init; } = "Healthy";
    public double LatencyMs { get; init; }
    public string Provider { get; init; } = string.Empty;
    public bool IsConnected { get; init; }
}

/// <summary>
/// Represents the RedisHealthDto type.
/// </summary>
public sealed record RedisHealthDto
{
    public string Status { get; init; } = "Healthy";
    public double LatencyMs { get; init; }
    public bool IsConnected { get; init; }
    public bool IsConfigured { get; init; }
    public string Mode { get; init; } = "Redis";
}

/// <summary>
/// Represents the ModuleHealthDto type.
/// </summary>
public sealed record ModuleHealthDto
{
    public string Name { get; init; } = string.Empty;
    public string RoutePrefix { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Status { get; init; } = "Active";
    public bool IsActive { get; init; } = true;
}
