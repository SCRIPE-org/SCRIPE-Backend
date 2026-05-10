using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Commands.UpdatePluginSettings;

public class UpdatePluginSettingsCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<UpdatePluginSettingsCommand>
{
    public async Task<Result> Handle(UpdatePluginSettingsCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (installation.Status == InstallationStatus.Uninstalling || installation.Status == InstallationStatus.Failed)
            return Result.Failure(Error.Validation("Cannot update settings of a plugin in this state"));

        installation.SettingsJson = request.SettingsJson;
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
