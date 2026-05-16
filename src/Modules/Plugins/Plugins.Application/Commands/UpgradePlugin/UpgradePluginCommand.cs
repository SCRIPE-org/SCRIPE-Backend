using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>Command to upgrade a plugin installation to a specific newer version.</summary>
public record UpgradePluginCommand(Guid InstallationId, Guid TenantId, Guid NewVersionId) : IRequest<Result>;
