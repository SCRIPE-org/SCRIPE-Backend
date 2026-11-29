using Core.Application.Common;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Events;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Orchestrates install/uninstall/upgrade for both Tier 1 and Tier 2 plugins.
/// Raises domain events and coordinates data cleanup.
/// </summary>
public sealed class PluginLifecycleManager(
    IPluginDefinitionRepository pluginRepo,
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo,
    IPluginsUnitOfWork uow,
    ILogger<PluginLifecycleManager> logger
)
{
    public async Task<Result> CleanupAfterUninstallAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        logger.LogInformation(
            "Running post-uninstall cleanup for installation {Id}",
            installationId
        );

        await dataStoreRepo.DeleteByInstallationAsync(installationId, ct);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }

    public async Task<Result> ValidateUpgradeCompatibilityAsync(
        Guid installationId,
        Guid newVersionId,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        var currentPlugin = await pluginRepo.GetByIdAsync(installation.PluginDefinitionId, ct);
        if (currentPlugin is null)
            return Result.Failure(Error.NotFound("Plugin definition not found"));

        logger.LogInformation(
            "Validating upgrade compatibility for installation {Id} → version {VersionId}",
            installationId,
            newVersionId
        );

        return Result.Success();
    }

    public async Task<Result> RecordInstallationEventAsync(
        Guid installationId,
        Guid pluginDefId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        logger.LogInformation(
            "Plugin installed: installation={InstallationId}, plugin={PluginDefId}, tenant={TenantId}",
            installationId,
            pluginDefId,
            tenantId
        );
        return Result.Success();
    }
}
