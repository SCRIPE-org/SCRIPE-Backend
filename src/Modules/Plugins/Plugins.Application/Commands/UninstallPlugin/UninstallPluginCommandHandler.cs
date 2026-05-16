using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UninstallPlugin;

/// <summary>
/// Handles plugin uninstallation. Validates tenant ownership,
/// transitions status to Uninstalling, and soft-deletes the installation record.
/// </summary>
public class UninstallPluginCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<UninstallPluginCommand, Result>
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
