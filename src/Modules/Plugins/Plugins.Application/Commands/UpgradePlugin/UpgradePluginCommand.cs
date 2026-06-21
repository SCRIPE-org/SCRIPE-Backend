using Core.Application.Abstractions;
using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>Command to upgrade a plugin installation to a specific newer version.
/// Requires the Plugins.MarketplaceInstall feature to be enabled for the tenant.
/// </summary>
public sealed record UpgradePluginCommand(Guid InstallationId, Guid TenantId, Guid NewVersionId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Plugins.MarketplaceInstall";
}
