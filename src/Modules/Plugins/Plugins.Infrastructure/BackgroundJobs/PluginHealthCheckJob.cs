using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.BackgroundJobs;

public class PluginHealthCheckJob(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    ILogger<PluginHealthCheckJob> logger
) : IAutoRegisteredJob
{
    public string JobId => "plugins-health-check";
    public string CronExpression => "*/5 * * * *";

    public async Task ExecuteAsync(CancellationToken ct)
    {
        var activeInstallations = await installationRepo.GetActiveByStatusAsync(InstallationStatus.Active, ct);

        foreach (var installation in activeInstallations)
        {
            try
            {
                var plugin = installation.PluginDefinition;
                if (plugin?.Tier != Domain.Enums.PluginTier.Tier2 || string.IsNullOrEmpty(plugin.BaseUrl))
                    continue;

                // For Tier 2 plugins: ping the health endpoint
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                var response = await http.GetAsync($"{plugin.BaseUrl.TrimEnd('/')}/health", ct);
                var wasHealthy = installation.HealthCheckPassing;
                installation.HealthCheckPassing = response.IsSuccessStatusCode;
                installation.LastHealthCheckAt = DateTime.UtcNow;

                if (wasHealthy != installation.HealthCheckPassing)
                    logger.LogWarning("Plugin {Key} health changed to {Healthy}", plugin.Key, installation.HealthCheckPassing);

                installationRepo.Update(installation);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Health check failed for installation {Id}", installation.Id);
                installation.HealthCheckPassing = false;
                installation.LastHealthCheckAt = DateTime.UtcNow;
                installationRepo.Update(installation);
            }
        }

        await uow.SaveChangesAsync(ct);
    }
}
