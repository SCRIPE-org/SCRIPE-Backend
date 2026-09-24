using System.Diagnostics;
using System.Runtime.InteropServices;
using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.PlatformHealth;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Infrastructure service for sampling real-time runtime CLR vitals,
/// database and Redis dependency latencies, and registered module states.
/// Operates strictly within managed CLR boundaries and sanitizes internal topology.
/// </summary>
public sealed class PlatformHealthService : IPlatformHealthService
{
    private readonly IdentityDbContext _dbContext;
    private readonly ModuleRegistry _moduleRegistry;
    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<PlatformHealthService> _logger;

    public PlatformHealthService(
        IdentityDbContext dbContext,
        ModuleRegistry moduleRegistry,
        IServiceProvider serviceProvider,
        ILogger<PlatformHealthService> logger
    )
    {
        _dbContext = dbContext;
        _moduleRegistry = moduleRegistry;
        _redis = serviceProvider.GetService<IConnectionMultiplexer>();
        _logger = logger;
    }

    public async Task<PlatformHealthResponse> GetHealthAsync(CancellationToken ct = default)
    {
        var currentProcess = Process.GetCurrentProcess();
        var startTimeUtc = currentProcess.StartTime.ToUniversalTime();
        var uptime = DateTime.UtcNow - startTimeUtc;

        // 1. CLR Runtime Telemetry (Grounded in real CLR APIs)
        var managedHeapBytes = GC.GetTotalMemory(forceFullCollection: false);
        var workingSetBytes = currentProcess.WorkingSet64;

        ThreadPool.GetAvailableThreads(out var availableWorkers, out var availableIo);
        ThreadPool.GetMaxThreads(out var maxWorkers, out var maxIo);

        var runtimeVitals = new RuntimeVitalsDto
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
            ClrVersion = RuntimeInformation.FrameworkDescription
        };

        // 2. Database Dependency Latency Ping
        var dbHealth = await CheckDatabaseLatencyAsync(ct);

        // 3. Redis Dependency Latency Ping
        var redisHealth = await CheckRedisLatencyAsync();

        // 4. Module Registry Dynamic Matrix
        var registeredModules = _moduleRegistry.GetAll()
            .Select(m => new ModuleHealthDto
            {
                Name = m.Name,
                RoutePrefix = m.RoutePrefix,
                Version = m.Version,
                Status = "Active",
                IsActive = true
            })
            .OrderBy(m => m.Name)
            .ToList();

        // Overall status evaluation
        var overallStatus = "Healthy";
        if (dbHealth.Status != "Healthy" || (redisHealth.IsConfigured && redisHealth.Status != "Healthy"))
        {
            overallStatus = dbHealth.Status == "Unhealthy" || redisHealth.Status == "Unhealthy"
                ? "Unhealthy"
                : "Degraded";
        }

        return new PlatformHealthResponse
        {
            Status = overallStatus,
            Timestamp = DateTime.UtcNow,
            Runtime = runtimeVitals,
            Infrastructure = new InfrastructureHealthDto
            {
                Database = dbHealth,
                Redis = redisHealth
            },
            Modules = registeredModules
        };
    }

    private async Task<DatabaseHealthDto> CheckDatabaseLatencyAsync(CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(ct);
            sw.Stop();

            var latencyMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2);
            var provider = _dbContext.Database.ProviderName ?? "Relational";

            return new DatabaseHealthDto
            {
                Status = canConnect ? (latencyMs > 250 ? "Degraded" : "Healthy") : "Unhealthy",
                LatencyMs = latencyMs,
                Provider = provider.Split('.').LastOrDefault() ?? provider,
                IsConnected = canConnect
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Database latency ping failed.");
            return new DatabaseHealthDto
            {
                Status = "Unhealthy",
                LatencyMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                Provider = "Unknown",
                IsConnected = false
            };
        }
    }

    private async Task<RedisHealthDto> CheckRedisLatencyAsync()
    {
        if (_redis is null)
        {
            return new RedisHealthDto
            {
                Status = "Healthy",
                LatencyMs = 0,
                IsConnected = false,
                IsConfigured = false,
                Mode = "InMemory"
            };
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var db = _redis.GetDatabase();
            await db.PingAsync();
            sw.Stop();

            var latencyMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2);
            return new RedisHealthDto
            {
                Status = latencyMs > 100 ? "Degraded" : "Healthy",
                LatencyMs = latencyMs,
                IsConnected = _redis.IsConnected,
                IsConfigured = true,
                Mode = "Redis"
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "Redis latency ping failed.");
            return new RedisHealthDto
            {
                Status = "Unhealthy",
                LatencyMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2),
                IsConnected = false,
                IsConfigured = true,
                Mode = "Redis"
            };
        }
    }

    private static string FormatUptime(TimeSpan span)
    {
        if (span.TotalDays >= 1)
            return $"{(int)span.TotalDays}d {span.Hours}h {span.Minutes}m";
        if (span.TotalHours >= 1)
            return $"{span.Hours}h {span.Minutes}m {span.Seconds}s";
        return $"{span.Minutes}m {span.Seconds}s";
    }

    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        var order = 0;
        double len = bytes;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }
}
