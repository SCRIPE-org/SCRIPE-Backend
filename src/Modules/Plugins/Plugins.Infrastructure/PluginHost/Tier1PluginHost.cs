using Core.Application.Abstractions.Plugins;
using Core.Application.Common;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Manages Tier 1 (certified/internal) plugin lifecycle.
/// Tier 1 plugins run in-process and register their services via IPluginStartup.
/// </summary>
public sealed class Tier1PluginHost(
    IPluginDefinitionRepository pluginRepo,
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    ILogger<Tier1PluginHost> logger
) : IPluginHost
{
    public async Task<Result<Guid>> InstallAsync(Guid pluginDefId, Guid tenantId, Guid installedByUserId, CancellationToken ct)
    {
        var plugin = await pluginRepo.GetByIdAsync(pluginDefId, ct);
        if (plugin is null || plugin.Tier != PluginTier.Tier1)
            return Result.Failure<Guid>(Error.NotFound("Tier 1 plugin not found"));

        logger.LogInformation("Installing Tier 1 plugin {Key} for tenant {TenantId}", plugin.Key, tenantId);
        return Result.Success(Guid.NewGuid());
    }

    public async Task<Result> UninstallAsync(Guid installationId, Guid tenantId, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        logger.LogInformation("Uninstalling Tier 1 plugin installation {Id}", installationId);
        installationRepo.Delete(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ActivateAsync(Guid installationId, Guid tenantId, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        installation.Status = InstallationStatus.Active;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeactivateAsync(Guid installationId, Guid tenantId, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        installation.Status = InstallationStatus.Disabled;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> UpgradeAsync(Guid installationId, Guid tenantId, Guid newVersionId, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        installation.PluginVersionId = newVersionId;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
