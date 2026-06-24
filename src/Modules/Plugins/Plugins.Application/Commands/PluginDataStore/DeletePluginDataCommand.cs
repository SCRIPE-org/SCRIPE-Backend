using Core.Application.Caching;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.PluginDataStore;

/// <summary>Command to delete a single key-value entry from a plugin's data store.</summary>
public sealed record DeletePluginDataCommand(Guid InstallationId, Guid TenantId, string Namespace, string Key) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["PluginData:"];
}
