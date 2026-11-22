using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.UpdatePluginSettings;

/// <summary>Command to update the JSON settings configuration for a plugin installation.</summary>
/// <summary>
/// Represents the UpdatePluginSettingsCommand type.
/// </summary>
public sealed record UpdatePluginSettingsCommand(
    Guid InstallationId,
    Guid TenantId,
    string SettingsJson
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["PluginSettings:"];
    public string RequiredFeatureName => "Plugins.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- "plugincatalog", shared with
    /// <see cref="Plugins.Application.Commands.UpdatePluginDefinition.UpdatePluginDefinitionCommand"/>
    /// and <see cref="Plugins.Application.Commands.UpgradePlugin.UpgradePluginCommand"/> (all
    /// three surface through <c>PluginCatalogController</c>, which carries no <c>[Resource]</c>
    /// override). Restriction candidate: <see cref="SettingsJson"/> -- commonly holds a
    /// tenant-admin's own third-party API keys for the installed plugin, a high-value target
    /// despite being a single opaque field.
    /// </summary>
    public string RestrictableResource => "plugincatalog";
}
