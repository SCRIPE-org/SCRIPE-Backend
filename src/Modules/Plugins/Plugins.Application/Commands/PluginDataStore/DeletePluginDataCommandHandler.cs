using Core.Application.Common;
using Core.Application.Cqrs;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

public class DeletePluginDataCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo,
    IPluginsUnitOfWork uow
) : ICommandHandler<DeletePluginDataCommand>
{
    public async Task<Result> Handle(DeletePluginDataCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("Plugin installation not found"));

        await dataStoreRepo.DeleteAsync(request.InstallationId, request.Namespace, request.Key, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
