using Plugins.Domain.Enums;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

/// <summary>
/// Command to register a new plugin definition with full metadata, tier configuration,
/// and optional developer association. Created in Draft status.
/// </summary>
public record RegisterPluginDefinitionCommand(
    string Key,
    string Name,
    string NameAr,
    string Description,
    string DescriptionAr,
    PluginTier Tier,
    PluginScope Scope,
    string ManifestJson,
    string? IconUrl,
    int? ColorHue,
    double? ColorChroma,
    string? WorkspaceKey,
    string? AssemblyName,
    string? EntryPointType,
    string? BaseUrl,
    string? FrontendUrl,
    string? WebhookUrl,
    Guid? DeveloperTenantId
) : IRequest<Result<Guid>>;
