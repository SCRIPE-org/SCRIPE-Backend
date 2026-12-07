using AstraFlow.Mediator;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Handles deletion of a plugin data store entry.
/// Validates tenant ownership of the installation before deleting.
/// </summary>
public sealed class DeletePluginDataCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<DeletePluginDataCommand, Result>
{
    public async Task<Result> Handle(DeletePluginDataCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (
            installation is null
            || installation.IsDeleted
            || installation.TenantId != request.TenantId
            || installation.Id != request.CallerInstallationId
        )
            return Result.Failure(Error.NotFound("Plugin installation not found"));

        if (installation.Status != InstallationStatus.Active)
            return Result.Failure(
                Error.Forbidden(
                    "Plugins.InstallationInactive",
                    "Plugin installation is not active."
                )
            );

        if (
            !PluginRuntimePermissions.HasGrant(
                installation,
                request.TenantId,
                PluginRuntimePermissions.DataStoreWrite
            )
        )
            return Result.Failure(
                Error.Forbidden(
                    "Plugins.PermissionDenied",
                    $"Plugin installation lacks required permission '{PluginRuntimePermissions.DataStoreWrite}'."
                )
            );

        await dataStoreRepo.DeleteAsync(request.InstallationId, request.Namespace, request.Key, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
