using Core.Infrastructure.Architecture;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.PlatformHealth;
using Identity.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Infrastructure service for sampling real-time runtime CLR vitals,
/// database and Redis dependency latencies, and registered module states.
/// Operates strictly within managed CLR boundaries and sanitizes internal topology.
/// </summary>
public sealed partial class PlatformHealthService : IPlatformHealthService
{
    private readonly IdentityDbContext _dbContext;
    private readonly ModuleRegistry _moduleRegistry;
    private readonly IConnectionMultiplexer? _redis;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<PlatformHealthService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlatformHealthService"/> class.
    /// </summary>
    /// <param name="dbContext">Identity module EF Core context for latency checks.</param>
    /// <param name="moduleRegistry">Registry of loaded platform modules.</param>
    /// <param name="serviceProvider">Service provider for optional health-check and Redis services.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    public PlatformHealthService(
        IdentityDbContext dbContext,
        ModuleRegistry moduleRegistry,
        IServiceProvider serviceProvider,
        ILogger<PlatformHealthService> logger
    )
    {
        _dbContext = dbContext;
        _moduleRegistry = moduleRegistry;
        _serviceProvider = serviceProvider;
        _redis = serviceProvider.GetService<IConnectionMultiplexer>();
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<PlatformHealthResponse> GetHealthAsync(CancellationToken ct = default)
    {
        var runtimeVitals = CollectRuntimeVitals();
        var dbHealth = await CheckDatabaseLatencyAsync(ct);
        var redisHealth = await CheckRedisLatencyAsync();

        var registeredModules = _moduleRegistry
            .GetAll()
            .Select(m => new ModuleHealthDto
            {
                Name = m.Name,
                RoutePrefix = m.RoutePrefix,
                Version = m.Version,
                Status = "Active",
                IsActive = true,
            })
            .OrderBy(m => m.Name)
            .ToList();

        var (healthCheckItems, externalDeps, incidents) = await SampleHealthChecksAsync(ct);

        AppendFallbackChecks(healthCheckItems, externalDeps, dbHealth, redisHealth);

        var totalChecks = healthCheckItems.Count;
        var healthyChecks = healthCheckItems.Count(c =>
            c.Status.Equals("Healthy", StringComparison.OrdinalIgnoreCase)
        );
        var healthScore =
            totalChecks > 0 ? (int)Math.Round((double)healthyChecks / totalChecks * 100) : 100;

        var overallStatus = EvaluateOverallStatus(
            dbHealth,
            redisHealth,
            healthCheckItems,
            healthyChecks,
            totalChecks
        );

        return new PlatformHealthResponse
        {
            Status = overallStatus,
            Timestamp = DateTime.UtcNow,
            HealthScore = healthScore,
            TotalChecks = totalChecks,
            HealthyChecks = healthyChecks,
            Runtime = runtimeVitals,
            Infrastructure = new InfrastructureHealthDto
            {
                Database = dbHealth,
                Redis = redisHealth,
            },
            Modules = registeredModules,
            Checks = healthCheckItems,
            ExternalDependencies = externalDeps,
            Incidents = incidents,
        };
    }

    private static string EvaluateOverallStatus(
        DatabaseHealthDto dbHealth,
        RedisHealthDto redisHealth,
        IReadOnlyCollection<HealthCheckItemDto> healthCheckItems,
        int healthyChecks,
        int totalChecks
    )
    {
        if (
            dbHealth.Status == "Healthy"
            && (!redisHealth.IsConfigured || redisHealth.Status == "Healthy")
            && healthyChecks == totalChecks
        )
        {
            return "Healthy";
        }

        return
            dbHealth.Status == "Unhealthy"
            || redisHealth.Status == "Unhealthy"
            || healthCheckItems.Any(c =>
                c.Status.Equals("Unhealthy", StringComparison.OrdinalIgnoreCase)
            )
            ? "Unhealthy"
            : "Degraded";
    }
}
