using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Architecture;

/// <summary>
/// Startup hosted service that validates the resolved deployment mode,
/// ensures configuration consistency, and logs the runtime architecture state.
/// </summary>
public class DeploymentModeValidator : IHostedService
{
    private readonly IConfiguration _configuration;
    private readonly IOptions<ArchitectureOptions> _archOptions;
    private readonly ILogger<DeploymentModeValidator> _logger;

    public DeploymentModeValidator(
        IConfiguration configuration,
        IOptions<ArchitectureOptions> archOptions,
        ILogger<DeploymentModeValidator> logger
    )
    {
        _configuration = configuration;
        _archOptions = archOptions;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var mode = _archOptions.Value.GetEffectiveMode(_configuration);
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "Monolith";

        _logger.LogInformation(
            @"
 ══════════════════════════════════════════════════════════════════════════
  SCRIPE PLATFORM RUNTIME ARCHITECTURE
 ══════════════════════════════════════════════════════════════════════════
  Active Mode:      {Mode}
  Server Role:      {Role}
  Event Bus:        {EventBus}
  Database Mode:    {DbMode}
 ══════════════════════════════════════════════════════════════════════════",
            mode.ToString().ToUpperInvariant(),
            moduleName,
            _configuration["EventBus:Provider"] ?? "InProcess",
            _configuration["Database:Mode"] ?? "Single"
        );

        // Validate Gateway Configuration
        if (mode == ArchitectureMode.Gateway)
        {
            var servicesSection = _configuration.GetSection("ServiceDiscovery:Services");
            if (!servicesSection.Exists() || !servicesSection.GetChildren().Any())
            {
                throw new InvalidOperationException(
                    "FATAL: Gateway mode requires 'ServiceDiscovery:Services' to be configured with downstream routing targets. "
                        + "Please check your appsettings or environment variables."
                );
            }
        }

        // Validate Microservice Event Bus Configuration
        if (
            mode == ArchitectureMode.Microservice
            || (mode == ArchitectureMode.ServerRole && _archOptions.Value.IsMicroservice)
        )
        {
            var eventBusProvider = _configuration["EventBus:Provider"];
            if (string.Equals(eventBusProvider, "InProcess", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "WARNING: Running a split host in Microservice configuration but using 'InProcess' EventBus. "
                        + "Cross-service integration events will not be delivered across processes. "
                        + "Ensure this is intentional for local development only!"
                );
            }
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
