using Core.Application.Cqrs;

namespace Plugins.Application.Commands.PluginDataStore;

public record DeletePluginDataCommand(Guid InstallationId, Guid TenantId, string Namespace, string Key) : ICommand;
