using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.UninstallPlugin;

public class UninstallPluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<UninstallPluginCommand>
{
    public async Task<Result> Handle(UninstallPluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        installation.Status = InstallationStatus.Uninstalling;
        installationRepo.Delete(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
