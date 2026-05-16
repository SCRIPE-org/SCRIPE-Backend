using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to create or update a key-value entry in a plugin's data store.</summary>
public record SetPluginDataCommand(
    Guid InstallationId,
    Guid TenantId,
    string Namespace,
    string Key,
    string ValueJson
) : IRequest<Result>;
