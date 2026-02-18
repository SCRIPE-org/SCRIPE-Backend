using System.Text.Json;
using API.Health;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace API.Extensions;

public static class HealthCheckExtensions
{
    public static IServiceCollection AddHealthCheckConfiguration(this IServiceCollection services)
    {
        services
            .AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "db", "sql" })
            .AddCheck<ReadinessHealthCheck>("readiness", tags: new[] { "ready" })
            .AddCheck<ModuleHealthCheck>("modules", tags: new[] { "modules" });

        return services;
    }

    public static WebApplication MapHealthCheckEndpoints(this WebApplication app)
    {
        // S0.19: Detailed health — requires auth (exposes internal infrastructure details)
        app.MapHealthChecks(
                "/health",
                new HealthCheckOptions
                {
                    Predicate = _ => true,
                    ResponseWriter = async (context, report) =>
                    {
                        context.Response.ContentType = "application/json";
                        var result = JsonSerializer.Serialize(
                            new
                            {
                                status = report.Status.ToString(),
                                checks = report.Entries.Select(e => new
                                {
                                    name = e.Key,
                                    status = e.Value.Status.ToString(),
                                    description = e.Value.Description,
                                }),
                            }
                        );
                        await context.Response.WriteAsync(result);
                    },
                }
            )
            .RequireAuthorization();

        app.MapHealthChecks(
            "/health/ready",
            new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }
        );

        app.MapHealthChecks(
            "/health/live",
            new HealthCheckOptions
            {
                Predicate = _ => false, // Just returns 200 if app is running
            }
        );

        return app;
    }
}
