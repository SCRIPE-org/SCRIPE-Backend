using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>Command to upgrade a plugin installation to a specific newer version.
/// Requires the Plugins.MarketplaceInstall feature to be enabled for the tenant.
/// </summary>
public sealed record UpgradePluginCommand(Guid InstallationId, Guid TenantId, Guid NewVersionId)
    : ICommand,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";

    /// <summary>
    /// FLS write-path enforcement resource key -- "plugincatalog", shared with
    /// <see cref="Plugins.Application.Commands.UpdatePluginDefinition.UpdatePluginDefinitionCommand"/>
    /// and <see cref="Plugins.Application.Commands.UpdatePluginSettings.UpdatePluginSettingsCommand"/>
    /// (all three surface through <c>PluginCatalogController</c>, no <c>[Resource]</c> override).
    /// Restriction candidate: <see cref="NewVersionId"/> -- the pointer this command writes to
    /// <c>PluginInstallation.PluginVersionId</c>. Weak signal on its own (a version pointer, not
    /// personal/financial data), wired for structural consistency with the shared resource key.
    /// </summary>
    public string RestrictableResource => "plugincatalog";
}
