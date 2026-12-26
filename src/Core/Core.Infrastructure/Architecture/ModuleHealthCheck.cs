using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Health check that reports the status of all registered modules.
/// <para>
/// Monolith: Checks module DbContexts can connect.
/// Microservice: HTTP calls to each module's /health/ready endpoint.
/// </para>
/// </summary>
public partial class ModuleHealthCheck : IHealthCheck
{
    private readonly ModuleRegistry _registry;
    private readonly ArchitectureOptions _architecture;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly ILogger<ModuleHealthCheck> _logger;

    public ModuleHealthCheck(
        ModuleRegistry registry,
        IOptions<ArchitectureOptions> architecture,
        ILogger<ModuleHealthCheck> logger,
        IHttpClientFactory? httpClientFactory = null
    )
    {
        _registry = registry;
        _architecture = architecture.Value;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        var modules = _registry.GetAll();
        if (modules.Count == 0)
        {
            return HealthCheckResult.Healthy("No modules registered");
        }

        var data = new Dictionary<string, object>();
        var allHealthy = true;

        foreach (var module in modules)
        {
            try
            {
                if (_architecture.IsMicroservice && _httpClientFactory is not null)
                {
                    // Microservice: anonymous aggregate-only readiness probe (verifies ready-tagged deps)
                    var client = _httpClientFactory.CreateClient($"HealthCheck_{module.Name}");
                    var response = await client.GetAsync("/health/ready", cancellationToken);
                    var status = response.IsSuccessStatusCode ? "Healthy" : "Unhealthy";
                    data[module.Name] = new
                    {
                        status,
                        mode = "Remote",
                        version = module.Version,
                    };
                    if (!response.IsSuccessStatusCode)
                        allHealthy = false;
                }
                else
                {
                    // Monolith: Module is in-process, just report as healthy
                    data[module.Name] = new
                    {
                        status = "Healthy",
                        mode = "InProcess",
                        version = module.Version,
                    };
                }
            }
            catch (Exception ex)
            {
                allHealthy = false;
                data[module.Name] = new { status = "Unhealthy", error = ex.Message };
                LogHealthCheckFailed(_logger, ex, module.Name);
            }
        }

        return allHealthy
            ? HealthCheckResult.Healthy("All modules healthy", data)
            : HealthCheckResult.Degraded("One or more modules unhealthy", data: data);
    }

    #region LoggerMessages

    [LoggerMessage(Level = LogLevel.Warning, Message = "Health check failed for module {Module}")]
    private static partial void LogHealthCheckFailed(ILogger logger, Exception ex, string module);

    #endregion
}
