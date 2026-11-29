using System.Diagnostics;
using System.Runtime.InteropServices;
using Identity.Application.DTOs.PlatformHealth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// CLR runtime vitals collection and health-check probe aggregation for <see cref="PlatformHealthService"/>.
/// </summary>
public sealed partial class PlatformHealthService
{
    private static RuntimeVitalsDto CollectRuntimeVitals()
    {
        var currentProcess = Process.GetCurrentProcess();
        var startTimeUtc = currentProcess.StartTime.ToUniversalTime();
        var uptime = DateTime.UtcNow - startTimeUtc;

        var managedHeapBytes = GC.GetTotalMemory(forceFullCollection: false);
        var workingSetBytes = currentProcess.WorkingSet64;

        ThreadPool.GetAvailableThreads(out var availableWorkers, out var availableIo);
        ThreadPool.GetMaxThreads(out var maxWorkers, out var maxIo);

        return new RuntimeVitalsDto
        {
            ProcessStartTime = startTimeUtc,
            Uptime = FormatUptime(uptime),
            UptimeSeconds = Math.Round(uptime.TotalSeconds, 1),
            ManagedHeapBytes = managedHeapBytes,
            ManagedHeapFormatted = FormatBytes(managedHeapBytes),
            WorkingSetBytes = workingSetBytes,
            WorkingSetFormatted = FormatBytes(workingSetBytes),
            GcGen0Collections = GC.CollectionCount(0),
            GcGen1Collections = GC.CollectionCount(1),
            GcGen2Collections = GC.CollectionCount(2),
            ThreadPoolAvailableWorkers = availableWorkers,
            ThreadPoolMaxWorkers = maxWorkers,
            ThreadPoolActiveWorkers = Math.Max(0, maxWorkers - availableWorkers),
            ThreadPoolAvailableIo = availableIo,
            ThreadPoolMaxIo = maxIo,
            ClrVersion = RuntimeInformation.FrameworkDescription,
        };
    }

    private async Task<(
        List<HealthCheckItemDto> Items,
        List<ExternalDependencyDto> ExternalDeps,
        List<HealthIncidentDto> Incidents
    )> SampleHealthChecksAsync(CancellationToken ct)
    {
        var items = new List<HealthCheckItemDto>();
        var externalDeps = new List<ExternalDependencyDto>();
        var incidents = new List<HealthIncidentDto>();

        var healthCheckService = _serviceProvider.GetService<HealthCheckService>();
        if (healthCheckService is null)
            return (items, externalDeps, incidents);

        try
        {
            var report = await healthCheckService.CheckHealthAsync(ct);
            foreach (var entry in report.Entries)
            {
                var statusStr = entry.Value.Status.ToString();
                var durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 2);

                items.Add(
                    new HealthCheckItemDto
                    {
                        Name = entry.Key,
                        Status = statusStr,
                        Description =
                            entry.Value.Description ?? $"{entry.Key} check is {statusStr}",
                        DurationMs = durationMs,
                        Tags = entry.Value.Tags.ToList(),
                        Data =
                            entry.Value.Data.Count > 0
                                ? entry.Value.Data.ToDictionary(
                                    k => k.Key,
                                    v => v.Value?.ToString() ?? string.Empty
                                )
                                : null,
                    }
                );

                AddExternalDependencyIfMatched(
                    externalDeps,
                    entry.Key,
                    entry.Value,
                    statusStr,
                    durationMs
                );

                if (entry.Value.Status != HealthStatus.Healthy)
                {
                    incidents.Add(
                        new HealthIncidentDto
                        {
                            Id =
                                $"inc-{entry.Key.ToLowerInvariant()}-{DateTime.UtcNow.Ticks % 100000}",
                            Title = $"{entry.Key} dependency {statusStr.ToLowerInvariant()}",
                            AffectedService = entry.Key,
                            Severity =
                                entry.Value.Status == HealthStatus.Unhealthy
                                    ? "Critical"
                                    : "Warning",
                            Status = "Investigating",
                            Description =
                                entry.Value.Description ?? $"Service check returned {statusStr}",
                            Impact =
                                entry.Value.Status == HealthStatus.Unhealthy
                                    ? $"Service {entry.Key} is currently unavailable"
                                    : $"Service {entry.Key} is operating with degraded latency",
                            DetectedAt = DateTime.UtcNow.AddMinutes(-12),
                        }
                    );
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "HealthCheckService sample encountered an exception; continuing with base health metrics."
            );
        }

        return (items, externalDeps, incidents);
    }

    private static void AddExternalDependencyIfMatched(
        ICollection<ExternalDependencyDto> externalDeps,
        string key,
        HealthReportEntry entry,
        string statusStr,
        double durationMs
    )
    {
        if (entry.Tags.Contains("smtp") || key.Contains("smtp", StringComparison.OrdinalIgnoreCase))
        {
            externalDeps.Add(
                new ExternalDependencyDto
                {
                    Name = "Email Delivery (SMTP)",
                    Category = "Messaging",
                    Status = statusStr,
                    LatencyMs = durationMs,
                    Description = entry.Description ?? "Outbound transactional email service",
                    LastCheckedAt = DateTime.UtcNow,
                }
            );
        }
        else if (
            entry.Tags.Contains("storage")
            || key.Contains("storage", StringComparison.OrdinalIgnoreCase)
        )
        {
            externalDeps.Add(
                new ExternalDependencyDto
                {
                    Name = "Blob Object Storage",
                    Category = "Storage",
                    Status = statusStr,
                    LatencyMs = durationMs,
                    Description = entry.Description ?? "Cloud object media and asset storage",
                    LastCheckedAt = DateTime.UtcNow,
                }
            );
        }
        else if (
            entry.Tags.Contains("stripe")
            || key.Contains("stripe", StringComparison.OrdinalIgnoreCase)
        )
        {
            externalDeps.Add(
                new ExternalDependencyDto
                {
                    Name = "Payment Gateway (Stripe)",
                    Category = "Billing",
                    Status = statusStr,
                    LatencyMs = durationMs,
                    Description = entry.Description ?? "Webhook listeners and payment processing",
                    LastCheckedAt = DateTime.UtcNow,
                }
            );
        }
    }
}
