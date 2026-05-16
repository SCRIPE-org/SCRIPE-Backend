using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Handles plugin version upgrades. Validates tenant ownership, verifies the new version
/// belongs to the same plugin definition, and updates the installation's version reference.
/// </summary>
public class UpgradePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginVersionRepository versionRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UpgradePluginCommand, Result>
{
    public async Task<Result> Handle(UpgradePluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        var newVersion = await versionRepo.GetByIdAsync(request.NewVersionId, ct);
        if (newVersion is null || newVersion.PluginDefinitionId != installation.PluginDefinitionId)
            return Result.Failure(Error.Validation("Invalid version for this plugin"));

        installation.PluginVersionId = request.NewVersionId;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
