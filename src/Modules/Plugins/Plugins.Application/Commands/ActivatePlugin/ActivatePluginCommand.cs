using AstraFlow.Mediator;

namespace Plugins.Application.Commands.ActivatePlugin;

public record ActivatePluginCommand(Guid InstallationId, Guid TenantId) : IRequest<Result>;
