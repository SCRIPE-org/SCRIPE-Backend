using AstraFlow.OpenTelemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Core.Infrastructure.Observability;

/// <summary>
/// DI extension to wire OpenTelemetry tracing, metrics, and log correlation.
/// Automatically adapts to:
///   - Dev (Aspire Dashboard via OTLP) / Prod (Jaeger, Grafana Tempo, Datadog via OTLP)
///   - Monolith (service = "Platform") / Microservice (service = "Platform.Identity", "Platform.Orders", etc.)
/// </summary>
public static class ObservabilityConfiguration
{
    /// <summary>
    /// Register OpenTelemetry tracing and metrics with config-driven exporters.
    /// Automatically detects MODULE_NAME env var for microservice mode.
    /// </summary>
    public static IServiceCollection AddScripeObservability(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        var options =
            configuration.GetSection(ObservabilityOptions.SectionName).Get<ObservabilityOptions>()
            ?? new ObservabilityOptions();

        services.Configure<ObservabilityOptions>(
            configuration.GetSection(ObservabilityOptions.SectionName)
        );

        // ── Resolve Service Name (monolith vs microservice) ──
        var moduleName = System.Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
        var serviceName =
            string.IsNullOrEmpty(moduleName)
            || moduleName.Equals("Gateway", StringComparison.OrdinalIgnoreCase)
                ? options.ServiceName // Monolith: uses configured service name
                : $"{options.ServiceName}.{moduleName}"; // Microservice: "ServiceName.Identity"

        // ── Resolve Instance ID (for distinguishing replicas) ──
        var instanceId =
            options.ServiceInstanceId
            ?? $"{System.Environment.MachineName}-{System.Environment.ProcessId}";

        // ── Resolve Environment ──
        var environment =
            options.Environment
            ?? System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";

        var resourceBuilder = ResourceBuilder
            .CreateDefault()
            .AddService(
                serviceName: serviceName,
                serviceVersion: "1.0.0",
                serviceInstanceId: instanceId
            )
            .AddAttributes(
                new Dictionary<string, object>
                {
                    ["deployment.environment"] = environment,
                    [$"{ScripeDiagnostics.MetricsPrefix}.module"] = string.IsNullOrEmpty(moduleName)
                        ? "Monolith"
                        : moduleName,
                    [$"{ScripeDiagnostics.MetricsPrefix}.architecture"] = string.IsNullOrEmpty(
                        moduleName
                    )
                        ? "Monolith"
                        : "Microservice",
                }
            );

        // ── Tracing ──────────────────────────────────────────
        if (options.EnableTracing)
        {
            services
                .AddOpenTelemetry()
                .WithTracing(tracing =>
                {
                    tracing
                        .SetResourceBuilder(resourceBuilder)
                        .SetSampler(new TraceIdRatioBasedSampler(options.TraceSampleRatio))
                        .AddSource(ScripeDiagnostics.ServiceName)
                        .AddSource($"{ScripeDiagnostics.ServiceName}.*") // Module-specific sources
                        .AddSource("SCRIPE.Mediator") // TracingBehavior spans
                        .AddSource(AstraFlowTelemetryNames.ActivitySourceName) // "AstraFlow" ActivitySource
                        .AddAspNetCoreInstrumentation(opts =>
                        {
                            // Filter out noise: health, swagger, hangfire, static files
                            opts.Filter = context =>
                            {
                                var path = context.Request.Path.Value ?? "";
                                return !path.StartsWith(
                                        "/health",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !path.StartsWith(
                                        "/swagger",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !path.StartsWith(
                                        "/hangfire",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    && !path.StartsWith("/_", StringComparison.OrdinalIgnoreCase) // SignalR negotiate
                                    && !path.Contains('.', StringComparison.Ordinal); // static files
                            };

                            opts.RecordException = true;
                        })
                        .AddHttpClientInstrumentation(opts =>
                        {
                            opts.RecordException = true;
                            // Filter outgoing calls to tag with target service
                            opts.EnrichWithHttpRequestMessage = (activity, request) =>
                            {
                                activity.SetTag("http.request.target", request.RequestUri?.Host);
                            };
                        })
                        .AddEntityFrameworkCoreInstrumentation(opts =>
                        {
                            opts.SetDbStatementForText = true;
                        })
                        .AddProcessor<SpanUrlQueryRedactionProcessor>();

                    ConfigureTraceExporter(tracing, options);
                });
        }

        // ── Metrics ──────────────────────────────────────────
        if (options.EnableMetrics)
        {
            services
                .AddOpenTelemetry()
                .WithMetrics(metrics =>
                {
                    metrics
                        .SetResourceBuilder(resourceBuilder)
                        .AddMeter(ScripeDiagnostics.ServiceName)
                        .AddMeter("SCRIPE.Identity.Navigation")
                        .AddMeter(AstraFlowTelemetryNames.MeterName) // "AstraFlow" Meter
                        .AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation()
                        .AddRuntimeInstrumentation();

                    ConfigureMetricExporter(metrics, options);

                    // Prometheus: always-on scrape endpoint at /metrics
                    // Works alongside OTLP (dual export)
                    if (options.EnablePrometheus)
                    {
                        metrics.AddPrometheusExporter();
                    }
                });
        }

        return services;
    }

    private static void ConfigureTraceExporter(
        TracerProviderBuilder builder,
        ObservabilityOptions options
    )
    {
        switch (options.ExporterType.ToUpperInvariant())
        {
            case "OTLP":
                if (!string.IsNullOrEmpty(options.OtlpEndpoint))
                {
                    builder.AddOtlpExporter(o => o.Endpoint = new Uri(options.OtlpEndpoint));
                }
                else
                {
                    builder.AddOtlpExporter(); // Default: localhost:4317
                }
                break;

            case "NONE":
                // Do not register any push trace exporter
                break;

            case "CONSOLE":
            default:
                builder.AddConsoleExporter();
                break;
        }
    }

    private static void ConfigureMetricExporter(
        MeterProviderBuilder builder,
        ObservabilityOptions options
    )
    {
        switch (options.ExporterType.ToUpperInvariant())
        {
            case "OTLP":
                if (!string.IsNullOrEmpty(options.OtlpEndpoint))
                {
                    builder.AddOtlpExporter(o => o.Endpoint = new Uri(options.OtlpEndpoint));
                }
                else
                {
                    builder.AddOtlpExporter();
                }
                break;

            case "NONE":
                // Do not register any push metric exporter (relies solely on Prometheus /metrics scrape endpoint)
                break;

            case "CONSOLE":
            default:
                builder.AddConsoleExporter();
                break;
        }
    }
}
