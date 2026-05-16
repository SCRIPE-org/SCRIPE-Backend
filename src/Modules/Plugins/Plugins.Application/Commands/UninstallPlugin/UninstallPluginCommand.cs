using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UninstallPlugin;

public record UninstallPluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>;
