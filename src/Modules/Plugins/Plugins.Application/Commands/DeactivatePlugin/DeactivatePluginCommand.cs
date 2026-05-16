using AstraFlow.Mediator;

namespace Plugins.Application.Commands.DeactivatePlugin;

public record DeactivatePluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>;
