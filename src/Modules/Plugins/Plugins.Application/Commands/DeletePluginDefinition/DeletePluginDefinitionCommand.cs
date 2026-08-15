using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Plugins.Application.Commands.DeletePluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for delete plugin definition command.
/// Contains fields such as Id.
/// </summary>
public sealed record DeletePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to delete.</summary>
    Guid Id
) : ICommand<bool>, IInvalidatesCache, IRequireFeature
{
    public string[] CachePrefixesToInvalidate => ["PluginDefinition:"];
    public string RequiredFeatureName => "Plugins.Enabled";
}
