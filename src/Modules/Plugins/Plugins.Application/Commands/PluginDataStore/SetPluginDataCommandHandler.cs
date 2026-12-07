using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Plugins.Application.Abstractions;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>
/// Handles upsert of a plugin data store entry. Validates tenant ownership,
/// enforces storage quota via IFeatureChecker, and creates or updates the entry.
/// </summary>
public sealed class SetPluginDataCommandHandler(
    IPluginInstallationRepository installationRepo,
    IPluginDataStoreRepository dataStoreRepo,
    IFeatureChecker featureChecker,
    IPluginsUnitOfWork uow
) : IRequestHandler<SetPluginDataCommand, Result>
{
    public async Task<Result> Handle(SetPluginDataCommand request, CancellationToken ct)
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

        var existing = await dataStoreRepo.GetAsync(
            request.InstallationId,
            request.Namespace,
            request.Key,
            ct
        );
        var sizeBytes = Encoding.UTF8.GetByteCount(request.ValueJson);

        // Quota check
        var maxSize = await featureChecker.GetLimitAsync(
            request.TenantId,
            "Plugins.DataStoreSizeBytes",
            ct
        );
        if (maxSize >= 0) // -1 means unlimited
        {
            var currentTotalSize = await dataStoreRepo.GetTotalSizeByTenantAsync(
                request.TenantId,
                ct
            );
            var additionalSize = existing is not null
                ? sizeBytes - existing.ValueSizeBytes
                : sizeBytes;
            if (currentTotalSize + additionalSize > maxSize)
                return Result.Failure(
                    Error.Validation(
                        $"Plugin data store quota exceeded. Maximum allowed: {maxSize} bytes."
                    )
                );
        }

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
