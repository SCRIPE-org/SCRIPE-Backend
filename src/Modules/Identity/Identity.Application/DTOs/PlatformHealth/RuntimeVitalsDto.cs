namespace Identity.Application.DTOs.PlatformHealth;

/// <summary>
/// Represents .NET runtime, memory, garbage collection, and thread pool health metrics.
/// </summary>
public sealed record RuntimeVitalsDto
{
    /// <summary>Gets the UTC timestamp when the host process started.</summary>
    public DateTime ProcessStartTime { get; init; }

    /// <summary>Gets the human-readable process uptime duration.</summary>
    public string Uptime { get; init; } = string.Empty;

    /// <summary>Gets the total process uptime in seconds.</summary>
    public double UptimeSeconds { get; init; }

    /// <summary>Gets the allocated managed GC heap size in bytes.</summary>
    public long ManagedHeapBytes { get; init; }

    /// <summary>Gets the formatted human-readable managed heap size.</summary>
    public string ManagedHeapFormatted { get; init; } = string.Empty;

    /// <summary>Gets the process physical working set memory usage in bytes.</summary>
    public long WorkingSetBytes { get; init; }

    /// <summary>Gets the formatted human-readable working set memory usage.</summary>
    public string WorkingSetFormatted { get; init; } = string.Empty;

    /// <summary>Gets the cumulative Generation 0 garbage collection count.</summary>
    public int GcGen0Collections { get; init; }

    /// <summary>Gets the cumulative Generation 1 garbage collection count.</summary>
    public int GcGen1Collections { get; init; }

    /// <summary>Gets the cumulative Generation 2 garbage collection count.</summary>
    public int GcGen2Collections { get; init; }

    /// <summary>Gets the number of currently available worker threads in the thread pool.</summary>
    public int ThreadPoolAvailableWorkers { get; init; }

    /// <summary>Gets the maximum configured worker threads in the thread pool.</summary>
    public int ThreadPoolMaxWorkers { get; init; }

    /// <summary>Gets the number of active worker threads currently executing work.</summary>
    public int ThreadPoolActiveWorkers { get; init; }

    /// <summary>Gets the number of currently available I/O completion threads.</summary>
    public int ThreadPoolAvailableIo { get; init; }

    /// <summary>Gets the maximum configured I/O completion threads in the thread pool.</summary>
    public int ThreadPoolMaxIo { get; init; }

    /// <summary>Gets the .NET Common Language Runtime version string.</summary>
    public string ClrVersion { get; init; } = string.Empty;
}
