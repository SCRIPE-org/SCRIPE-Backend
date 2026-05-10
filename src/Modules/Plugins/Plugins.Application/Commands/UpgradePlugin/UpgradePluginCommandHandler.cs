using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.UpgradePlugin;

public class UpgradePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginVersionRepository versionRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<UpgradePluginCommand>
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
