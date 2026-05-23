using AstraFlow.Mediator;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Command to roll back a plugin installation to its previously active version.
/// Safe to use when an upgrade introduces regressions or compatibility issues.
/// Requires the Plugins.MarketplaceInstall feature to be enabled for the tenant.
/// </summary>
public record RollbackPluginInstallationCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid PreviousVersionId
) : IRequest<Result>;
