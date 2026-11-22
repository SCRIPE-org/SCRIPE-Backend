using Core.Application.Abstractions.Plugins;
using Core.Application.Common;
using Microsoft.Extensions.Logging;
using Plugins.Application.Abstractions;
using Plugins.Domain.Entities;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Infrastructure.PluginHost;

/// <summary>
/// Manages Tier 1 (certified/internal) plugin installation lifecycle records
/// (install/uninstall/activate/deactivate/upgrade of the <see cref="PluginInstallation"/> row).
///
/// <para>
/// <b>Not yet implemented:</b> Tier 1 plugins are documented elsewhere as running in-process
/// and registering their services via <c>IPluginStartup</c>, but no such in-process execution
/// exists today -- there is no <c>Assembly.Load</c>/<c>AssemblyLoadContext</c>-based loading or
/// reflection-driven service registration anywhere in this codebase, and this class never reads
/// <c>IPluginStartup</c>. This host currently only manages the lifecycle row; it does not load,
/// start, or execute any plugin code. Registered in DI (<c>IPluginHost</c>) but never actually
/// resolved/injected anywhere else -- every command handler that touches installations goes
/// straight to <see cref="Plugins.Domain.Interfaces.IPluginInstallationRepository"/> instead.
/// </para>
/// </summary>
public sealed class Tier1PluginHost(
    IPluginDefinitionRepository pluginRepo,
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow,
    ILogger<Tier1PluginHost> logger
) : IPluginHost
{
    public async Task<Result<Guid>> InstallAsync(
        Guid pluginDefId,
        Guid tenantId,
        Guid installedByUserId,
        CancellationToken ct
    )
    {
        var plugin = await pluginRepo.GetByIdAsync(pluginDefId, ct);
        if (plugin is null || plugin.Tier != PluginTier.Tier1)
            return Result.Failure<Guid>(Error.NotFound("Tier 1 plugin not found"));

        // Check if already installed for this tenant
        var existing = await installationRepo.GetByTenantAndPluginAsync(tenantId, pluginDefId, ct);
        if (existing is not null)
            return Result.Failure<Guid>(
                Error.Conflict($"Plugin '{plugin.Key}' is already installed for this tenant.")
            );

        // Resolve the latest version for this plugin (if any)
        Guid? latestVersionId = null;
        if (plugin.Versions?.Count > 0)
            latestVersionId =
                plugin
                    .Versions.OrderByDescending(v => v.ReleasedAt)
                    .FirstOrDefault(v => v.IsLatest)
                    ?.Id
                ?? plugin.Versions.OrderByDescending(v => v.ReleasedAt).First().Id;

        if (latestVersionId is null)
            return Result.Failure<Guid>(
                Error.Validation(
                    $"Plugin '{plugin.Key}' has no released version. Publish a version before installing."
                )
            );

        var installation = new PluginInstallation
        {
            Id = Guid.NewGuid(),
            PluginDefinitionId = pluginDefId,
            TenantId = tenantId,
            InstalledByUserId = installedByUserId,
            PluginVersionId = latestVersionId.Value,
            Status = InstallationStatus.Active, // Tier 1 plugins activate immediately (in-process)
            InstalledAt = DateTime.UtcNow,
            HealthCheckPassing = true, // In-process: always healthy
            ConsecutiveHealthCheckFails = 0,
        };

        await installationRepo.AddAsync(installation, ct);
        await uow.SaveChangesAsync(ct);

        logger.LogInformation(
            "Installed Tier 1 plugin {Key} for tenant {TenantId} with installation ID {InstallationId}",
            plugin.Key,
            tenantId,
            installation.Id
        );

        return Result.Success(installation.Id);
    }

    public async Task<Result> UninstallAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        logger.LogInformation("Uninstalling Tier 1 plugin installation {Id}", installationId);
        installationRepo.Delete(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> ActivateAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        installation.Status = InstallationStatus.Active;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeactivateAsync(
        Guid installationId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var installation = await installationRepo.GetByIdAsync(installationId, ct);
        if (installation is null || installation.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        installation.Status = InstallationStatus.Disabled;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> UpgradeAsync(
        Guid installationId,
        Guid tenantId,
        Guid newVersionId,
        CancellationToken ct
    )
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
