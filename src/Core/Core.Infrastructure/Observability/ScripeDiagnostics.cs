using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Core.Infrastructure.Observability;

/// <summary>
/// Central diagnostics hub for the platform.
/// Provides a shared ActivitySource (tracing) and Meter (metrics) for the entire application.
/// Call <see cref="Initialize"/> at startup to set the service name from BrandingSettings.
/// </summary>
public static class ScripeDiagnostics
{
    // ── Configurable Service Name ─────────────────────────────────
    private static string _serviceName = "SCRIPE";
    private static string _metricsPrefix = "scripe";
    private static bool _initialized;

    /// <summary>
    /// Initialize diagnostics with platform branding. Call once at startup.
    /// </summary>
    public static void Initialize(string serviceName, string metricsPrefix)
    {
        if (_initialized)
            return;
        _serviceName = serviceName;
        _metricsPrefix = metricsPrefix;
        _initialized = true;

        // Re-create sources with correct name
        ActivitySource = new ActivitySource(_serviceName, "1.0.0");
        Meter = new Meter(_serviceName, "1.0.0");

        // Re-create metrics with branded prefix
        RequestCount = Meter.CreateCounter<long>(
            $"{_metricsPrefix}.http.requests.total",
            "requests",
            "Total number of HTTP requests processed"
        );
        RequestDuration = Meter.CreateHistogram<double>(
            $"{_metricsPrefix}.http.requests.duration",
            "ms",
            "HTTP request duration in milliseconds"
        );
        ErrorCount = Meter.CreateCounter<long>(
            $"{_metricsPrefix}.http.errors.total",
            "errors",
            "Total number of 5xx error responses"
        );
        AuthFailureCount = Meter.CreateCounter<long>(
            $"{_metricsPrefix}.auth.failures.total",
            "failures",
            "Total number of authentication/authorization failures"
        );
        ActiveSignalRConnections = Meter.CreateUpDownCounter<int>(
            $"{_metricsPrefix}.signalr.connections.active",
            "connections",
            "Number of active SignalR connections"
        );
        MediatorRequestCount = Meter.CreateCounter<long>(
            $"{_metricsPrefix}.mediator.requests.total",
            "requests",
            "Total number of mediator requests processed"
        );
        MediatorRequestDuration = Meter.CreateHistogram<double>(
            $"{_metricsPrefix}.mediator.requests.duration",
            "ms",
            "Mediator request processing duration in milliseconds"
        );
    }

    /// <summary>Current service name (from BrandingSettings or default).</summary>
    public static string ServiceName => _serviceName;

    /// <summary>Current metrics prefix (from BrandingSettings or default).</summary>
    public static string MetricsPrefix => _metricsPrefix;

    // ── Tracing ──────────────────────────────────────────────────
    /// <summary>
    /// Primary ActivitySource for creating trace spans.
    /// Usage: using var activity = ScripeDiagnostics.ActivitySource.StartActivity("OperationName");
    /// </summary>
    public static ActivitySource ActivitySource = new(_serviceName, "1.0.0");

    // ── Metrics ──────────────────────────────────────────────────
    /// <summary>Primary Meter for recording metrics.</summary>
    public static Meter Meter = new(_serviceName, "1.0.0");

    /// <summary>Total HTTP requests processed (tagged by method, route, status_code).</summary>
    public static Counter<long> RequestCount = Meter.CreateCounter<long>(
        "scripe.http.requests.total",
        "requests",
        "Total number of HTTP requests processed"
    );

    /// <summary>HTTP request duration in milliseconds (tagged by method, route, status_code).</summary>
    public static Histogram<double> RequestDuration = Meter.CreateHistogram<double>(
        "scripe.http.requests.duration",
        "ms",
        "HTTP request duration in milliseconds"
    );

    /// <summary>Total server errors (5xx responses).</summary>
    public static Counter<long> ErrorCount = Meter.CreateCounter<long>(
        "scripe.http.errors.total",
        "errors",
        "Total number of 5xx error responses"
    );

    /// <summary>Total authentication failures (401/403).</summary>
    public static Counter<long> AuthFailureCount = Meter.CreateCounter<long>(
        "scripe.auth.failures.total",
        "failures",
        "Total number of authentication/authorization failures"
    );

    /// <summary>Currently active SignalR connections.</summary>
    public static UpDownCounter<int> ActiveSignalRConnections = Meter.CreateUpDownCounter<int>(
        "scripe.signalr.connections.active",
        "connections",
        "Number of active SignalR connections"
    );

    /// <summary>Total mediator commands/queries processed (tagged by handler type).</summary>
    public static Counter<long> MediatorRequestCount = Meter.CreateCounter<long>(
        "scripe.mediator.requests.total",
        "requests",
        "Total number of mediator requests processed"
    );

    /// <summary>Mediator request duration in milliseconds (tagged by handler type).</summary>
    public static Histogram<double> MediatorRequestDuration = Meter.CreateHistogram<double>(
        "scripe.mediator.requests.duration",
        "ms",
        "Mediator request processing duration in milliseconds"
    );

    // ── Helper Methods ───────────────────────────────────────────

    /// <summary>
    /// Start a custom activity (trace span) with platform naming convention.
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
        return new ActivitySource($"{_serviceName}.{moduleName}", "1.0.0");
    }
}
