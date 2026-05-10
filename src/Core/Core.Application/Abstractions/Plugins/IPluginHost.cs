using Core.Application.Common;

namespace Core.Application.Abstractions.Plugins;

public interface IPluginHost
{
    Task<Result<Guid>> InstallAsync(Guid pluginDefId, Guid tenantId, Guid installedByUserId, CancellationToken ct);
    Task<Result> UninstallAsync(Guid installationId, Guid tenantId, CancellationToken ct);
    Task<Result> ActivateAsync(Guid installationId, Guid tenantId, CancellationToken ct);
    Task<Result> DeactivateAsync(Guid installationId, Guid tenantId, CancellationToken ct);
    Task<Result> UpgradeAsync(Guid installationId, Guid tenantId, Guid newVersionId, CancellationToken ct);
}
