using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.ActivatePlugin;

public class ActivatePluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<ActivatePluginCommand, Result>
{
    public async Task<Result> Handle(ActivatePluginCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.TenantId != request.TenantId)
            return Result.Failure(Error.Forbidden("Access denied"));

        if (installation.Status == InstallationStatus.Active)
            return Result.Success();

        installation.Status = InstallationStatus.Active;
        installationRepo.Update(installation);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
