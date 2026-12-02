using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.PublishPluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for publish plugin definition command.
/// Contains fields such as Id.
/// </summary>
public sealed record PublishPluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to publish.</summary>
    Guid Id
) : ICommand<bool>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
