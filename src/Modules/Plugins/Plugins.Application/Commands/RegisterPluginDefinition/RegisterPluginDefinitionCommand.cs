using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using Plugins.Domain.Enums;

namespace Plugins.Application.Commands.RegisterPluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for register plugin definition command.
/// Contains fields such as Key, Name, NameAr, Description.
/// </summary>
public sealed record RegisterPluginDefinitionCommand(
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
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
