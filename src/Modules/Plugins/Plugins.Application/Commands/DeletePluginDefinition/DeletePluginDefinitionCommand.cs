using AstraFlow.Mediator;

namespace Plugins.Application.Commands.DeletePluginDefinition;

/// <summary>
/// Command to delete (soft-delete) a plugin definition by its unique identifier.
///
/// Business Rules:
///   - A plugin definition cannot be deleted if it has active installations.
///   - Uses the NEXORA soft-delete pattern (sets IsDeleted = true, DeletedAt = UtcNow).
///   - Platform-admin only — requires "plugins_definition.delete" permission.
/// </summary>
public record DeletePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to delete.</summary>
    Guid Id
) : IRequest<Result<bool>>;
