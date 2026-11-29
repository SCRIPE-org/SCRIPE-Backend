using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;
using Plugins.Domain.Enums;
using Plugins.Domain.Interfaces;

namespace Plugins.Application.Commands.UpdatePluginSettings;

/// <summary>
/// Handles plugin settings updates. Validates tenant ownership and
/// rejects updates for installations in Uninstalling or Failed states.
/// </summary>
public sealed class UpdatePluginSettingsCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UpdatePluginSettingsCommand, Result>
{
    public async Task<Result> Handle(UpdatePluginSettingsCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("Installation not found"));

        if (
            installation.Status == InstallationStatus.Uninstalling
            || installation.Status == InstallationStatus.Failed
        )
            return Result.Failure(
                Error.Validation("Cannot update settings of a plugin in this state")
            );

        installation.SettingsJson = request.SettingsJson;
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
