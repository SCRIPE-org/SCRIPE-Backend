using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Plugins.Domain.Enums;

namespace Plugins.Application.Commands.UpdatePluginDefinition;

/// <summary>
/// Command payload record used to execute state changes for update plugin definition command.
/// Contains fields such as Id, Name, NameAr, Description.
/// </summary>
public sealed record UpdatePluginDefinitionCommand(
    /// <summary>The unique identifier of the plugin definition to update.</summary>
    Guid Id,
    /// <summary>Display name (English).</summary>
    string Name,
    /// <summary>Display name (Arabic).</summary>
    string NameAr,
    /// <summary>Plugin description (English).</summary>
    string Description,
    /// <summary>Plugin description (Arabic).</summary>
    string DescriptionAr,
    /// <summary>Licensing tier — Free, Paid, or Enterprise.</summary>
    PluginTier Tier,
    /// <summary>Deployment scope — Global, TenantIsolated, or Shared.</summary>
    PluginScope Scope,
    /// <summary>JSON manifest containing plugin capabilities and configuration schema.</summary>
    string ManifestJson,
    /// <summary>URL to the plugin's icon image.</summary>
    string? IconUrl,
    /// <summary>Color hue (0–360) for the plugin tile in the catalog.</summary>
    int? ColorHue,
    /// <summary>Color chroma for the plugin tile in the catalog.</summary>
    double? ColorChroma,
    /// <summary>Target workspace key in the admin navigation.</summary>
    string? WorkspaceKey,
    /// <summary>For native plugins: the assembly name to load.</summary>
    string? AssemblyName,
    /// <summary>For native plugins: the entry point type in the assembly.</summary>
    string? EntryPointType,
    /// <summary>For remote plugins: the base API URL.</summary>
    string? BaseUrl,
    /// <summary>For remote plugins: the frontend URL to embed.</summary>
    string? FrontendUrl,
    /// <summary>For webhook plugins: the webhook endpoint to call.</summary>
    string? WebhookUrl
) : ICommand<bool>, IInvalidatesCache, IRequireFeature
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["PluginDefinition:"];
    public string RequiredFeatureName => "Plugins.Enabled";
}
