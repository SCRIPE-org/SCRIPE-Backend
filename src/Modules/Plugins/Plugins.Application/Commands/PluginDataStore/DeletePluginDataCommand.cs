using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

public record DeletePluginDataCommand(Guid InstallationId, Guid TenantId, string Namespace, string Key) : IRequest<Result>;
