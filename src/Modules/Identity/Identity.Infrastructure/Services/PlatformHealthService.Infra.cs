using System.Diagnostics;
using Identity.Application.DTOs.PlatformHealth;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Database and Redis latency checks plus diagnostic formatting helpers for <see cref="PlatformHealthService"/>.
/// </summary>
public sealed partial class PlatformHealthService
{
    private static void AppendFallbackChecks(
        List<HealthCheckItemDto> healthCheckItems,
        List<ExternalDependencyDto> externalDeps,
        DatabaseHealthDto dbHealth,
        RedisHealthDto redisHealth
    )
    {
        if (
            !healthCheckItems.Any(c =>
                c.Name.Equals("database", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            healthCheckItems.Add(
                new HealthCheckItemDto
                {
                    Name = "database",
                    Status = dbHealth.Status,
                    Description = $"Database provider: {dbHealth.Provider}",
                    DurationMs = dbHealth.LatencyMs,
                    Tags = ["db", "infrastructure"],
                }
            );
        }

        if (!healthCheckItems.Any(c => c.Name.Equals("redis", StringComparison.OrdinalIgnoreCase)))
        {
            healthCheckItems.Add(
                new HealthCheckItemDto
                {
                    Name = "redis",
                    Status = redisHealth.Status,
                    Description = $"Distributed Cache mode: {redisHealth.Mode}",
                    DurationMs = redisHealth.LatencyMs,
                    Tags = ["cache", "infrastructure"],
                }
            );
        }

        if (externalDeps.Count == 0)
        {
            externalDeps.Add(
                new ExternalDependencyDto
                {
                    Name = "Database Provider",
                    Category = "Database",
                    Status = dbHealth.Status,
                    LatencyMs = dbHealth.LatencyMs,
                    Description = $"{dbHealth.Provider} connection ping",
                    LastCheckedAt = DateTime.UtcNow,
                }
            );
            externalDeps.Add(
                new ExternalDependencyDto
                {
                    Name = "Distributed Cache (Redis)",
                    Category = "Cache",
                    Status = redisHealth.Status,
                    LatencyMs = redisHealth.LatencyMs,
                    Description = $"Mode: {redisHealth.Mode}",
                    LastCheckedAt = DateTime.UtcNow,
                }
            );
        }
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
                IsConnected = canConnect,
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
                IsConnected = false,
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
                Mode = "InMemory",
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
                Mode = "Redis",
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
                Mode = "Redis",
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
        string[] sizes = ["B", "KB", "MB", "GB", "TB"];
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
