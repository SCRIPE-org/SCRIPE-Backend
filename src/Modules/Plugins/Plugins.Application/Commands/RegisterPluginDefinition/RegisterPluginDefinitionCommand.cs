using Core.Application.Cqrs;
using Plugins.Domain.Enums;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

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
) : ICommand<Guid>;
