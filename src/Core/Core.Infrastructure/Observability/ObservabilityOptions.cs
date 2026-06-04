namespace Core.Infrastructure.Observability;

/// <summary>
/// Configuration options for OpenTelemetry observability.
/// Bind from appsettings.json "Observability" section.
/// Supports dev/prod and monolith/microservice modes.
/// </summary>
public class ObservabilityOptions
{
    public const string SectionName = "Observability";

    /// <summary>
    /// Base service name reported to the telemetry backend.
    /// In microservice mode, MODULE_NAME is automatically appended (e.g. "SCRIPE.Identity").
    /// </summary>
    public string ServiceName { get; set; } = "SCRIPE";

    /// <summary>
    /// Exporter type: "Console" (fallback), "OTLP" (recommended for dev + prod).
    /// OTLP works with: Aspire Dashboard (dev), Jaeger, Grafana Tempo, Datadog, New Relic.
    /// </summary>
    public string ExporterType { get; set; } = "Console";

    /// <summary>
    /// OTLP endpoint for gRPC export.
    /// Dev: http://localhost:4317 (Aspire Dashboard)
    /// Prod: your collector endpoint
    /// </summary>
    public string? OtlpEndpoint { get; set; }

    /// <summary>
    /// Enable distributed tracing (ASP.NET Core, HttpClient, EF Core, SignalR).
    /// </summary>
    public bool EnableTracing { get; set; } = true;

    /// <summary>
    /// Enable metrics collection (request count, duration, errors, runtime).
    /// </summary>
    public bool EnableMetrics { get; set; } = true;

    /// <summary>
    /// Enable Serilog → OpenTelemetry log correlation (TraceId/SpanId in log entries).
    /// </summary>
    public bool EnableLogCorrelation { get; set; } = true;

    /// <summary>
    /// Sample ratio for tracing (0.0 = none, 1.0 = all).
    /// Dev: 1.0 (trace everything). Prod: 0.1–0.5 (reduce volume).
    /// </summary>
    public double TraceSampleRatio { get; set; } = 1.0;

    /// <summary>
    /// Optional service instance ID for distinguishing replicas.
    /// Auto-generated if not set (hostname + PID).
    /// </summary>
    public string? ServiceInstanceId { get; set; }

    /// <summary>
    /// Optional deployment environment tag (e.g. "development", "staging", "production").
    /// Auto-detected from ASPNETCORE_ENVIRONMENT if not set.
    /// </summary>
    public string? Environment { get; set; }

    /// <summary>
    /// Enable Prometheus /metrics scrape endpoint.
    /// Use alongside OTLP for production monitoring with Grafana.
    /// </summary>
    public bool EnablePrometheus { get; set; } = true;
}
