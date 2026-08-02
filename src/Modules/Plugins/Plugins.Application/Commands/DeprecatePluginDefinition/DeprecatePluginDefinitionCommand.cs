using AstraFlow.Mediator;
using Core.Application.Common;

namespace Plugins.Application.Commands.DeprecatePluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for deprecate plugin definition command.
/// Contains fields such as Id.
/// </summary>
public sealed record DeprecatePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to deprecate.</summary>
    Guid Id
) : ICommand<bool>, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.Enabled";
}
