using AstraFlow.Mediator;
using Core.Application.Common;

namespace Plugins.Application.Commands.PublishPluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for publish plugin definition command.
/// Contains fields such as Id.
/// </summary>
public sealed record PublishPluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to publish.</summary>
    Guid Id
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
