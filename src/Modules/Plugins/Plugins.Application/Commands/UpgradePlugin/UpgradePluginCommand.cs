using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpgradePlugin;

public record UpgradePluginCommand(Guid InstallationId, Guid TenantId, Guid NewVersionId) : IRequest<Result>;
