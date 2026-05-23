namespace Plugins.Application.Commands.PublishPluginDefinition;

/// <summary>
/// Command to publish a plugin definition, making it available in the tenant catalog.
///
/// Business Rules:
///   - Only Draft or Approved definitions can be published.
///   - Already-published definitions return a validation error.
///   - Platform-admin only — requires "plugins_definition.create" permission.
/// </summary>
public record PublishPluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to publish.</summary>
    Guid Id
) : IRequest<Result<bool>>;
