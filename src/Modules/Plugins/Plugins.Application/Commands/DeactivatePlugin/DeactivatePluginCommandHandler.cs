using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.DeactivatePlugin;

public class DeactivatePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<DeactivatePluginCommand>
{
    public async Task<Result> Handle(DeactivatePluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        installation.Status = InstallationStatus.Disabled;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
