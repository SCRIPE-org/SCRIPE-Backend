using System.Text.Json;
using API.Health;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace API.Extensions;

/// <summary>
/// Represents the HealthCheckExtensions type.
/// </summary>
public static class HealthCheckExtensions
{
    public static IServiceCollection AddHealthCheckConfiguration(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            // â”€â”€ Database (primary dependency) â”€â”€
            .AddCheck<DatabaseHealthCheck>(
                "database",
                HealthStatus.Unhealthy,
                tags: ["db", "ready", "startup", "deep"]
            )
            // â”€â”€ Redis (conditional — only relevant when Redis is configured) â”€â”€
            .AddCheck<RedisHealthCheck>(
                "redis",
                HealthStatus.Degraded,
                tags: ["cache", "ready", "deep"]
            )
            // â”€â”€ SMTP (email sending) â”€â”€
            .AddCheck<SmtpHealthCheck>("smtp", HealthStatus.Degraded, tags: ["smtp", "deep"])
            // â”€â”€ Blob Storage (file uploads) â”€â”€
            .AddCheck<StorageHealthCheck>(
                "storage",
                HealthStatus.Degraded,
                tags: ["storage", "deep"]
            )
            // â”€â”€ Startup (DB migrated + seed data present) â”€â”€
            .AddCheck<StartupHealthCheck>("startup", HealthStatus.Unhealthy, tags: ["startup"])
            // â”€â”€ Module Health (monolith: in-process / microservice: HTTP) â”€â”€
            .AddCheck<ModuleHealthCheck>(
                "modules",
                HealthStatus.Degraded,
                tags: ["modules", "ready", "deep"]
            )
            // Payment fulfillment backlog and Stripe webhook operational state
            .AddCheck<StripeWebhookOperationalHealthCheck>(
                "stripe_webhooks",
                HealthStatus.Degraded,
                tags: ["payments", "stripe", "ready", "deep"]
            )
            // â”€â”€ AstraFlow (handler/mapping registration integrity at startup) â”€â”€
            .AddCheck<AstraFlowHealthCheck>(
                "astraflow",
                HealthStatus.Degraded,
                tags: ["astraflow", "ready", "deep"]
            );

        return services;
    }

    public static WebApplication MapHealthCheckEndpoints(this WebApplication app)
    {
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // /health/live — Kubernetes LIVENESS probe
        // Always returns 200 if the process is alive. No dependency checks.
        // If this fails, K8s kills and restarts the pod.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        app.MapHealthChecks(
                "/health/live",
                new HealthCheckOptions
                {
                    Predicate = _ => false, // No checks — just 200 if process runs
                }
            )
            .AllowAnonymous();

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // /health/startup — Kubernetes STARTUP probe
        // Verifies DB is migrated and seed data exists.
        // K8s uses this to know when the pod is ready to receive traffic.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        app.MapHealthChecks(
                "/health/startup",
                new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains("startup"),
                    ResponseWriter = WriteJsonResponse,
                }
            )
            .AllowAnonymous();

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // /health/ready — Kubernetes READINESS probe
        // Checks critical runtime dependencies: DB + Redis + Modules.
        // If this fails, K8s removes the pod from load balancer endpoints.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        app.MapHealthChecks(
                "/health/ready",
                new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains("ready"),
                    ResponseWriter = WriteJsonResponse,
                }
            )
            .AllowAnonymous();

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // /health — Detailed health (requires authentication)
        // Shows all health checks with details. For admin dashboards.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        app.MapHealthChecks(
                "/health",
                new HealthCheckOptions
                {
                    Predicate = _ => true,
                    ResponseWriter = WriteDetailedJsonResponse,
                }
            )
            .RequireAuthorization();

        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        // /health/deep — Full deep health check (requires authentication)
        // Includes ALL checks: DB, Redis, SMTP, Storage, Modules.
        // Use for monitoring dashboards and incident investigation.
        // â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        app.MapHealthChecks(
                "/health/deep",
                new HealthCheckOptions
                {
                    Predicate = check => check.Tags.Contains("deep"),
                    ResponseWriter = WriteDetailedJsonResponse,
                }
            )
            .RequireAuthorization("PlatformAdminPolicy");

        return app;
    }

    /// <summary>
    /// Aggregate-only JSON response for public probes (startup, readiness).
    /// Per-check names and descriptions can expose internal diagnostics and are
    /// available only through the authenticated health endpoints.
    /// </summary>
    private static async Task WriteJsonResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var result = JsonSerializer.Serialize(
            new
            {
                status = report.Status.ToString(),
                duration = report.TotalDuration.TotalMilliseconds,
            },
            JsonOptions
        );

        await context.Response.WriteAsync(result);
    }

    /// <summary>
    /// Detailed JSON response with data and exception info (authenticated endpoints).
    /// </summary>
    private static async Task WriteDetailedJsonResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";

        var result = JsonSerializer.Serialize(
            new
            {
                status = report.Status.ToString(),
                duration_ms = report.TotalDuration.TotalMilliseconds,
                timestamp = DateTime.UtcNow,
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    description = e.Value.Description,
                    duration_ms = e.Value.Duration.TotalMilliseconds,
                    tags = e.Value.Tags,
                    data = e.Value.Data.Any()
                        ? e.Value.Data.ToDictionary(d => d.Key, d => d.Value?.ToString())
                        : null,
                    exception = e.Value.Exception != null
                        ? new
                        {
                            type = e.Value.Exception.GetType().Name,
                            message = e.Value.Exception.Message,
                        }
                        : null,
                }),
            },
            JsonOptions
        );

        await context.Response.WriteAsync(result);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };
}
