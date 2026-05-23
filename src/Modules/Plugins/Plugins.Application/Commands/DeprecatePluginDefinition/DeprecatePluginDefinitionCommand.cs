namespace Plugins.Application.Commands.DeprecatePluginDefinition;

/// <summary>
/// Command to deprecate a plugin definition.
///
/// Business Rules:
///   - Only Published definitions can be deprecated.
///   - Deprecated plugins are hidden from the catalog but existing installations remain active.
///   - Platform-admin only — requires "plugins_definition.update" permission.
/// </summary>
public record DeprecatePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to deprecate.</summary>
    Guid Id
) : IRequest<Result<bool>>;
