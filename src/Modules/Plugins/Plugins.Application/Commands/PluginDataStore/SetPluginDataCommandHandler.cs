using System.Text;
using Core.Application.Common;
using Plugins.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

public class SetPluginDataCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo,
    IPluginsUnitOfWork uow
) : IRequestHandler<SetPluginDataCommand, Result>
{
    public async Task<Result> Handle(SetPluginDataCommand request, CancellationToken ct)
    {
        var installation = await installationRepo.GetByIdAsync(request.InstallationId, ct);
        if (installation is null || installation.TenantId != request.TenantId)
            return Result.Failure(Error.NotFound("Plugin installation not found"));

        var existing = await dataStoreRepo.GetAsync(request.InstallationId, request.Namespace, request.Key, ct);
        var sizeBytes = Encoding.UTF8.GetByteCount(request.ValueJson);

        if (existing is not null)
        {
            existing.ValueJson = request.ValueJson;
            existing.ValueSizeBytes = sizeBytes;
            dataStoreRepo.Update(existing);
        }
        else
        {
            var entry = new Plugins.Domain.Entities.PluginDataStore
            {
                Id = Guid.NewGuid(),
                PluginInstallationId = request.InstallationId,
                TenantId = request.TenantId,
                Namespace = request.Namespace,
                Key = request.Key,
                ValueJson = request.ValueJson,
                ValueSizeBytes = sizeBytes,
            };
            await dataStoreRepo.AddAsync(entry, ct);
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
