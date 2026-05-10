using Core.Application.Cqrs;

namespace Plugins.Application.Commands.PluginDataStore;

public record SetPluginDataCommand(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    string Key,
    string ValueJson
) : ICommand;
