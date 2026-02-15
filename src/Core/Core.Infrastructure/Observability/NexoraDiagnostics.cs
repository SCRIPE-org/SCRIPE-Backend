using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Core.Infrastructure.Observability;

/// <summary>
/// Central diagnostics hub for NEXORA.
/// Provides a shared ActivitySource (tracing) and Meter (metrics) for the entire application.
/// Modules can create child ActivitySources if needed, but should use these pre-defined metrics.
/// </summary>
public static class NexoraDiagnostics
{
    public const string ServiceName = "NEXORA";

    // ── Tracing ──────────────────────────────────────────────────
    /// <summary>
    /// Primary ActivitySource for creating trace spans.
    /// Usage: using var activity = NexoraDiagnostics.ActivitySource.StartActivity("OperationName");
    /// </summary>
    public static readonly ActivitySource ActivitySource = new(ServiceName, "1.0.0");

    // ── Metrics ──────────────────────────────────────────────────
    /// <summary>
    /// Primary Meter for recording metrics.
    /// </summary>
    public static readonly Meter Meter = new(ServiceName, "1.0.0");

    /// <summary>Total HTTP requests processed (tagged by method, route, status_code).</summary>
    public static readonly Counter<long> RequestCount = Meter.CreateCounter<long>(
        "nexora.http.requests.total",
        "requests",
        "Total number of HTTP requests processed"
    );

    /// <summary>HTTP request duration in milliseconds (tagged by method, route, status_code).</summary>
    public static readonly Histogram<double> RequestDuration = Meter.CreateHistogram<double>(
        "nexora.http.requests.duration",
        "ms",
        "HTTP request duration in milliseconds"
    );

    /// <summary>Total server errors (5xx responses).</summary>
    public static readonly Counter<long> ErrorCount = Meter.CreateCounter<long>(
        "nexora.http.errors.total",
        "errors",
        "Total number of 5xx error responses"
    );

    /// <summary>Total authentication failures (401/403).</summary>
    public static readonly Counter<long> AuthFailureCount = Meter.CreateCounter<long>(
        "nexora.auth.failures.total",
        "failures",
        "Total number of authentication/authorization failures"
    );

    /// <summary>Currently active SignalR connections.</summary>
    public static readonly UpDownCounter<int> ActiveSignalRConnections =
        Meter.CreateUpDownCounter<int>(
            "nexora.signalr.connections.active",
            "connections",
            "Number of active SignalR connections"
        );

    /// <summary>Total MediatR commands/queries processed (tagged by handler type).</summary>
    public static readonly Counter<long> MediatRRequestCount = Meter.CreateCounter<long>(
        "nexora.mediatr.requests.total",
        "requests",
        "Total number of MediatR requests processed"
    );

    /// <summary>MediatR request duration in milliseconds (tagged by handler type).</summary>
    public static readonly Histogram<double> MediatRRequestDuration = Meter.CreateHistogram<double>(
        "nexora.mediatr.requests.duration",
        "ms",
        "MediatR request processing duration in milliseconds"
    );

    // ── Helper Methods ───────────────────────────────────────────

    /// <summary>
    /// Start a custom activity (trace span) with NEXORA naming convention.
    /// Returns null if tracing is not enabled or sampled out.
    /// </summary>
    public static Activity? StartActivity(
        string operationName,
        ActivityKind kind = ActivityKind.Internal
    )
    {
        return ActivitySource.StartActivity(operationName, kind);
    }

    /// <summary>
    /// Create a module-specific ActivitySource for per-module instrumentation.
    /// </summary>
    public static ActivitySource CreateModuleSource(string moduleName)
    {
        return new ActivitySource($"{ServiceName}.{moduleName}", "1.0.0");
    }
}
