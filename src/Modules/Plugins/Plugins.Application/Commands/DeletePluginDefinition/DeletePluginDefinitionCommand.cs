using Core.Application.Caching;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.DeletePluginDefinition;

/// <summary>
/// Command to delete (soft-delete) a plugin definition by its unique identifier.
///
/// Business Rules:
///   - A plugin definition cannot be deleted if it has active installations.
///   - Uses the SCRIPE soft-delete pattern (sets IsDeleted = true, DeletedAt = UtcNow).
///   - Platform-admin only — requires "plugins_definition.delete" permission.
/// </summary>
public sealed record DeletePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to delete.</summary>
    Guid Id
) : ICommand<bool>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["PluginDefinition:"];
}
