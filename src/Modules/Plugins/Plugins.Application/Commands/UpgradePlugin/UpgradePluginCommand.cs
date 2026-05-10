using Core.Application.Cqrs;

namespace Plugins.Application.Commands.UpgradePlugin;

public record UpgradePluginCommand(Guid InstallationId, Guid TenantId, Guid NewVersionId) : ICommand;
